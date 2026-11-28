// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the header X-Distill-Sign-In of an answer of the Telegram code, resend or password route: "waiting" = the same sign-in id
 * can be used again, "ended" = the server holds no sign-in any more after this answer. A missing header or any other value is
 * "missing": the dialog then treats the answer as unclear, never as one of the two. Only surrounding spaces are ignored.
 * @param value - The header value; null when the answer has none
 */
import { SIGN_IN_ENDED, SIGN_IN_WAITING } from '../constants/sign-in-state.constants';
import { SignInState } from '../models/telegram/sign-in-state.type';

export function signInStateOf(value: string | null): SignInState {
  const trimmed = value?.trim() ?? null;
  if (trimmed === SIGN_IN_WAITING) return 'waiting';
  return trimmed === SIGN_IN_ENDED ? 'ended' : 'missing';
}
