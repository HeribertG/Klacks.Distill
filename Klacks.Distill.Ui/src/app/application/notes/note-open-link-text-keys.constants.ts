// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MailOpenLinkRefusal } from '../../domain/models/notes/mail-open-link-refusal.type';

export const NOTE_OPEN_LINK_UNAVAILABLE_KEY = 'notes.open-error.unavailable';
export const NOTE_OPEN_LINK_RATE_LIMITED_KEY = 'notes.open-error.rate-limited';
export const NOTE_OPEN_LINK_RATE_LIMITED_SECOND_KEY = 'notes.open-error.rate-limited-second';
export const NOTE_OPEN_LINK_RATE_LIMITED_SECONDS_KEY = 'notes.open-error.rate-limited-seconds';
export const NOTE_OPEN_LINK_RATE_LIMITED_MINUTES_KEY = 'notes.open-error.rate-limited-minutes';

export const NOTE_OPEN_LINK_REFUSAL_KEYS: Readonly<Record<MailOpenLinkRefusal, string>> = {
  MessageGone: 'notes.open-error.gone',
  Ambiguous: 'notes.open-error.ambiguous',
  OpenLinksNotSetUp: 'notes.open-error.setup',
  OpenLinksNeedRenewal: 'notes.open-error.renew',
  MailboxNeedsSignIn: 'notes.open-error.sign-in',
  MicrosoftNotConfigured: 'notes.open-error.not-configured',
  NoOpenLink: 'notes.open-error.no-link',
  NotMailNote: 'notes.open-error.no-link',
  GraphThrottled: NOTE_OPEN_LINK_RATE_LIMITED_KEY,
  MicrosoftUnavailable: NOTE_OPEN_LINK_UNAVAILABLE_KEY,
  MicrosoftAnswerRefused: NOTE_OPEN_LINK_UNAVAILABLE_KEY,
  MicrosoftAppRejected: 'notes.open-error.app-rejected',
};

export const NOTE_OPEN_LINK_STATUS_FALLBACK_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: 'notes.open-error.not-found',
  [HttpStatus.CONFLICT]: NOTE_OPEN_LINK_REFUSAL_KEYS.Ambiguous,
  [HttpStatus.GONE]: NOTE_OPEN_LINK_REFUSAL_KEYS.MessageGone,
  [HttpStatus.TOO_MANY_REQUESTS]: NOTE_OPEN_LINK_REFUSAL_KEYS.GraphThrottled,
  [HttpStatus.BAD_GATEWAY]: NOTE_OPEN_LINK_UNAVAILABLE_KEY,
};
