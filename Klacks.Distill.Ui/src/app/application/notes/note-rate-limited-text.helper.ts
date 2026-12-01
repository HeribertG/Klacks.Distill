// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Chooses the text of "Microsoft is slowing down the requests" by the wait the API named: up to 90 seconds in seconds (with its own
 * singular for one second), above that in whole minutes rounded up, and no time at all when the wait is unknown. The number goes
 * in as the parameter "count"; unit and number are translated, never joined here.
 * @param seconds - The wait from Retry-After (1 to 3600), null when it is unknown
 */
import { RETRY_AFTER_SECONDS_DISPLAY_LIMIT } from '../../domain/constants/retry-after.constants';
import { SECONDS_PER_MINUTE } from '../../domain/constants/time.constants';
import {
  NOTE_OPEN_LINK_RATE_LIMITED_KEY,
  NOTE_OPEN_LINK_RATE_LIMITED_MINUTES_KEY,
  NOTE_OPEN_LINK_RATE_LIMITED_SECOND_KEY,
  NOTE_OPEN_LINK_RATE_LIMITED_SECONDS_KEY,
} from './note-open-link-text-keys.constants';
import { NoteOpenLinkText } from './note-open-link-text.interface';

const ONE_SECOND = 1;

export function noteRateLimitedText(seconds: number | null): NoteOpenLinkText {
  if (seconds === null) return { messageKey: NOTE_OPEN_LINK_RATE_LIMITED_KEY };
  if (seconds === ONE_SECOND) return { messageKey: NOTE_OPEN_LINK_RATE_LIMITED_SECOND_KEY };
  if (seconds <= RETRY_AFTER_SECONDS_DISPLAY_LIMIT) return { messageKey: NOTE_OPEN_LINK_RATE_LIMITED_SECONDS_KEY, messageParams: { count: seconds } };
  return { messageKey: NOTE_OPEN_LINK_RATE_LIMITED_MINUTES_KEY, messageParams: { count: Math.ceil(seconds / SECONDS_PER_MINUTE) } };
}
