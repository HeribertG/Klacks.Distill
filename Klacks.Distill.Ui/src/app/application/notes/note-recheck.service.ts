// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The check on return (features F36 and F37): remembers the mail, Telegram and Slack notes the owner opened in this tab and, when the
 * owner comes back to the tab (the window gets the focus again, or the document turns visible), asks the API once per note to check
 * its message in its source at once
 * (POST /api/notes/{id}/recheck) instead of waiting for the next fetch. Several return events in a row count once (debounced). Only
 * notes opened in the last ten minutes are asked, the newest first, at most five and one after the other (so one mailbox never gets
 * several logins at once), each at most once in fifteen seconds (the API refuses more). A note of any other chat (Mastodon, Signal,
 * WhatsApp, Hacker News, Misskey, Discourse) is never remembered, nor a mail-platform row with a chat context; a note the API refuses
 * as unknown or as one it cannot recheck (422), and a note that is no longer open, is forgotten. Every failure is silent: the next
 * fetch corrects the note anyway. The answered notes come out of rechecked, so a list can change its card in place.
 */
import { DOCUMENT } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, concatMap, debounceTime, EMPTY, filter, from, fromEvent, merge, Observable, Subject } from 'rxjs';
import { DOCUMENT_VISIBLE, VISIBILITY_CHANGE_EVENT } from '../../domain/constants/document-visibility.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { SLACK_PLATFORM, TELEGRAM_PLATFORM } from '../../domain/constants/chat-platforms.constants';
import { isChatMessage } from '../../domain/helpers/chat-message.helper';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { DataNotesService } from '../../infrastructure/api/data-notes.service';
import { CLOCK } from '../polling/clock.token';
import { statusOf } from '../shared/http-status.helper';
import { RECHECK_MAX_NOTES, RECHECK_MIN_INTERVAL_MS, RECHECK_OPENED_WINDOW_MS, RECHECK_RETURN_DEBOUNCE_MS } from './note-recheck.constants';

const FOCUS_EVENT = 'focus';
const FORGET_STATUSES: readonly number[] = [HttpStatus.NOT_FOUND, HttpStatus.UNPROCESSABLE_ENTITY];
const OPEN_STATE: NoteListItem['state'] = 'Open';
const RECHECKED_CHAT_PLATFORMS: readonly NoteListItem['platform'][] = [TELEGRAM_PLATFORM, SLACK_PLATFORM];

@Injectable({ providedIn: 'root' })
export class NoteRecheckService {
  private readonly api = inject(DataNotesService);
  private readonly document = inject(DOCUMENT);
  private readonly clock = inject(CLOCK);
  private readonly openedAt = new Map<string, number>();
  private readonly checkedAt = new Map<string, number>();
  private readonly answers = new Subject<NoteListItem>();

  readonly rechecked: Observable<NoteListItem> = this.answers.asObservable();

  constructor() {
    const visibility = fromEvent(this.document, VISIBILITY_CHANGE_EVENT);
    const view = this.document.defaultView;
    const returns = view === null ? visibility : merge(fromEvent(view, FOCUS_EVENT), visibility);
    returns
      .pipe(
        filter(() => this.document.visibilityState === DOCUMENT_VISIBLE),
        debounceTime(RECHECK_RETURN_DEBOUNCE_MS),
        takeUntilDestroyed(),
      )
      .subscribe(() => this.recheckOpened());
  }

  noteOpened(note: Pick<NoteListItem, 'messageRefId' | 'platform' | 'chatContext'>): void {
    if (!this.isRecheckable(note)) return;
    this.openedAt.delete(note.messageRefId);
    this.openedAt.set(note.messageRefId, this.clock());
  }

  private isRecheckable(note: Pick<NoteListItem, 'platform' | 'chatContext'>): boolean {
    return RECHECKED_CHAT_PLATFORMS.includes(note.platform) || !isChatMessage(note.platform, note.chatContext);
  }

  private recheckOpened(): void {
    const now = this.clock();
    for (const [id, at] of this.openedAt) {
      if (now - at > RECHECK_OPENED_WINDOW_MS) this.forget(id);
    }
    const due = [...this.openedAt.keys()]
      .reverse()
      .filter((id) => now - (this.checkedAt.get(id) ?? Number.NEGATIVE_INFINITY) >= RECHECK_MIN_INTERVAL_MS)
      .slice(0, RECHECK_MAX_NOTES);
    for (const id of due) this.checkedAt.set(id, now);
    from(due)
      .pipe(concatMap((id) => this.api.recheck(id).pipe(catchError((error: unknown) => this.failed(id, error)))))
      .subscribe((note) => {
        if (note.state !== OPEN_STATE) this.forget(note.messageRefId);
        this.answers.next(note);
      });
  }

  private failed(id: string, error: unknown): Observable<never> {
    if (FORGET_STATUSES.includes(statusOf(error))) this.forget(id);
    return EMPTY;
  }

  private forget(id: string): void {
    this.openedAt.delete(id);
    this.checkedAt.delete(id);
  }
}
