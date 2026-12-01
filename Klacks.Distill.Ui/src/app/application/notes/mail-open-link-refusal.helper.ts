// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the refusal kind a failed open-link request carries in its body ({ kind }). Gives the kind only when it is one the
 * API documents (a key of NOTE_OPEN_LINK_REFUSAL_KEYS); a missing body, another type or an unknown name gives null.
 * @param error - The error an HttpClient observable emitted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { MailOpenLinkRefusal } from '../../domain/models/notes/mail-open-link-refusal.type';
import { NOTE_OPEN_LINK_REFUSAL_KEYS } from './note-open-link-text-keys.constants';

export function refusalOf(error: unknown): MailOpenLinkRefusal | null {
  if (!(error instanceof HttpErrorResponse)) return null;
  const body: unknown = error.error;
  if (typeof body !== 'object' || body === null || !('kind' in body)) return null;
  const kind = body.kind;
  return typeof kind === 'string' && Object.hasOwn(NOTE_OPEN_LINK_REFUSAL_KEYS, kind) ? (kind as MailOpenLinkRefusal) : null;
}
