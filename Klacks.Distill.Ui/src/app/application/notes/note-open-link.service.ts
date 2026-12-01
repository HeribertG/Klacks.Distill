// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Asks the API for the address of a note's mail in Outlook on the web (POST /api/notes/{id}/open-link) and checks the answer
 * again in the browser: only an Exact link on an Outlook host (safeOutlookUrl) counts as resolved. A failure gives the i18n key
 * of its reason, chosen by the refusal kind in the body and only as a fallback by the status; a 401 gives no key (the sign-in
 * page takes over). A throttled answer (429) carries the wait of its Retry-After header in the text when the header is a valid
 * number of seconds, and a text without a time otherwise. The service holds no state, so any number of buttons may use it.
 * @param messageRefId - The message reference id of the note
 */
import { inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { safeOutlookUrl } from '../../domain/helpers/note-open-link.helper';
import { retryAfterSecondsOf } from '../../domain/helpers/retry-after.helper';
import { DataNotesService } from '../../infrastructure/api/data-notes.service';
import { statusOf } from '../shared/http-status.helper';
import { refusalOf } from './mail-open-link-refusal.helper';
import { NoteOpenLinkResult } from './note-open-link-result.type';
import { noteRateLimitedText } from './note-rate-limited-text.helper';
import {
  NOTE_OPEN_LINK_RATE_LIMITED_KEY,
  NOTE_OPEN_LINK_REFUSAL_KEYS,
  NOTE_OPEN_LINK_STATUS_FALLBACK_KEYS,
  NOTE_OPEN_LINK_UNAVAILABLE_KEY,
} from './note-open-link-text-keys.constants';

@Injectable({ providedIn: 'root' })
export class NoteOpenLinkService {
  private readonly api = inject(DataNotesService);

  resolve(messageRefId: string): Observable<NoteOpenLinkResult> {
    return this.api.resolveOpenLink(messageRefId).pipe(
      map((resolved): NoteOpenLinkResult => {
        const url = resolved.linkKind === 'Exact' ? safeOutlookUrl(resolved.url) : null;
        return url === null ? { kind: 'failed', messageKey: NOTE_OPEN_LINK_UNAVAILABLE_KEY } : { kind: 'resolved', url };
      }),
      catchError((error: unknown) => of<NoteOpenLinkResult>({ kind: 'failed', ...failureText(error) })),
    );
  }
}

const RETRY_AFTER_HEADER = 'Retry-After';

function failureText(error: unknown): { messageKey: string | null; messageParams?: Readonly<Record<string, number>> } {
  const status = statusOf(error);
  if (status === HttpStatus.UNAUTHORIZED) return { messageKey: null };
  const refusal = refusalOf(error);
  const key = refusal === null ? errorKeyFor(status, NOTE_OPEN_LINK_STATUS_FALLBACK_KEYS) : NOTE_OPEN_LINK_REFUSAL_KEYS[refusal];
  if (key !== NOTE_OPEN_LINK_RATE_LIMITED_KEY) return { messageKey: key };
  const header = error instanceof HttpErrorResponse ? error.headers.get(RETRY_AFTER_HEADER) : null;
  return noteRateLimitedText(retryAfterSecondsOf(header));
}
