// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The briefing ("Seit deinem letzten Besuch"): what the server says came in since the owner's last look. start (called by the shell)
 * reads it at once and again each time the page shows again after it was hidden (the browser event visibilitychange), so coming back
 * to the tab after a pause asks once; stop (the shell ends) ends that and drops the answer. The server alone decides whether the
 * briefing is offered (new notes and the pause since the last look is over) and keeps the last look: nothing is stored in the browser.
 * openPanel reads again and shows the panel (also when nothing is new); closePanel only hides it. markSeen (the close icon of the
 * banner, "Alle gesehen") sends back the end of the shown window, hides banner and panel and reads again; a failed "seen" keeps them
 * and leaves an i18n key. putAside hides banner and panel for now without "seen" (a point was clicked); the next read shows them
 * again when the server still offers the briefing. A newer read replaces an older one; a failed read keeps the last answer.
 * @param answer - The last good answer; null before the first one
 * @param panelOpen - The panel is shown
 * @param bannerShown - The server offers the briefing, the panel is closed and it was not put aside
 * @param busy - A "seen" is on its way
 * @param errorKey - i18n key of the last failed "seen"; null when there is none
 * @param readErrorKey - i18n key of the last failed read; null after a good one. stop ends a "seen" on its way: its answer is ignored
 */
import { computed, DestroyRef, DOCUMENT, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { map, Subject, switchMap } from 'rxjs';
import { DOCUMENT_VISIBLE, VISIBILITY_CHANGE_EVENT } from '../../domain/constants/document-visibility.constants';
import { BriefingAnswer } from '../../domain/models/briefing/briefing-answer.interface';
import { DataBriefingService } from '../../infrastructure/api/data-briefing.service';
import { errorKeyOfLoad, toLoadAnswer } from '../shared/load-answer.helper';

const SEEN_FAILED_KEY = 'notes.briefing.error.seen';

@Injectable({ providedIn: 'root' })
export class BriefingService {
  private readonly api = inject(DataBriefingService);
  private readonly document = inject(DOCUMENT);

  private readonly reads = new Subject<void>();
  private readonly current = signal<BriefingAnswer | null>(null);
  private readonly open = signal(false);
  private readonly aside = signal(false);
  private readonly sending = signal(false);
  private readonly error = signal<string | null>(null);
  private readonly readError = signal<string | null>(null);
  private started = false;
  private generation = 0;

  readonly answer = this.current.asReadonly();
  readonly panelOpen = this.open.asReadonly();
  readonly busy = this.sending.asReadonly();
  readonly errorKey = this.error.asReadonly();
  readonly readErrorKey = this.readError.asReadonly();
  readonly bannerShown = computed(() => this.current()?.offered === true && !this.open() && !this.aside());

  constructor() {
    const onVisibility = (): void => {
      if (this.started && this.document.visibilityState === DOCUMENT_VISIBLE) this.reload();
    };
    this.document.addEventListener(VISIBILITY_CHANGE_EVENT, onVisibility);
    inject(DestroyRef).onDestroy(() => this.document.removeEventListener(VISIBILITY_CHANGE_EVENT, onVisibility));
    this.reads
      .pipe(
        switchMap(() => {
          const generation = this.generation;
          return toLoadAnswer(this.api.get()).pipe(map((answer) => ({ answer, generation })));
        }),
        takeUntilDestroyed(),
      )
      .subscribe(({ answer, generation }) => {
        if (generation !== this.generation || !this.started) return;
        if (!answer.ok) {
          this.readError.set(errorKeyOfLoad(answer));
          return;
        }
        this.readError.set(null);
        this.current.set(answer.value);
        this.aside.set(false);
      });
  }

  start(): void {
    if (this.started) return;
    this.started = true;
    this.reload();
  }

  stop(): void {
    this.started = false;
    this.generation++;
    this.current.set(null);
    this.open.set(false);
    this.aside.set(false);
    this.error.set(null);
    this.readError.set(null);
    this.sending.set(false);
  }

  reload(): void {
    this.reads.next();
  }

  openPanel(): void {
    this.error.set(null);
    this.open.set(true);
    this.reload();
  }

  closePanel(): void {
    this.open.set(false);
  }

  putAside(): void {
    this.open.set(false);
    this.aside.set(true);
  }

  markSeen(): void {
    const answer = this.current();
    if (answer === null || this.sending()) return;
    const generation = this.generation;
    this.sending.set(true);
    this.error.set(null);
    this.api.seen({ untilUtc: answer.untilUtc }).subscribe({
      next: () => {
        if (generation !== this.generation) return;
        this.sending.set(false);
        this.open.set(false);
        this.aside.set(true);
        this.reload();
      },
      error: () => {
        if (generation !== this.generation) return;
        this.sending.set(false);
        this.error.set(SEEN_FAILED_KEY);
      },
    });
  }
}
