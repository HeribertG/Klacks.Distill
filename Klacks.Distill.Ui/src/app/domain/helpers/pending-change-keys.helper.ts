// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n keys of one announced change, shared by the banner of the shell and the tile of the profile page: the name of what was
 * announced (the kind of the sign-in log) and the line that names when it may be done (a passkey added on the recovery way: from when it
 * counts as the owner's). For the notice of what a sign-in cancelled (F47), a signed-out session signed in with a recovery code (kind
 * SignIn) has a name and a time line of its own.
 * @param change - One announced change of GET /api/session/pending-changes
 * @param notice - One thing the sign-in of this session cancelled
 */
import { SIGN_IN_EVENT_KIND_FALLBACK_KEY, SIGN_IN_EVENT_KIND_KEYS } from '../constants/sign-in-event-keys.constants';
import { PendingSecurityChange } from '../models/session/pending-security-change.interface';
import { SignInCancelNotice } from '../models/session/sign-in-cancel-notice.interface';

const PASSKEY_ADDED_KIND = 'PasskeyAdded';
const EFFECTIVE_KEY = 'profile.pending-changes.effective';
const TRUSTED_FROM_KEY = 'profile.pending-changes.trusted-from';
const SIGN_IN_KIND = 'SignIn';
const RECOVERY_SESSION_KEY = 'profile.pending-changes.notice.recovery-session';
const REQUESTED_KEY = 'profile.pending-changes.requested';
const SIGNED_IN_KEY = 'profile.pending-changes.notice.signed-in';

export function pendingChangeKindKey(change: PendingSecurityChange): string {
  return SIGN_IN_EVENT_KIND_KEYS[change.kind] ?? SIGN_IN_EVENT_KIND_FALLBACK_KEY;
}

export function pendingChangeDetailKey(change: PendingSecurityChange): string {
  return change.kind === PASSKEY_ADDED_KIND ? TRUSTED_FROM_KEY : EFFECTIVE_KEY;
}

export function cancelNoticeKindKey(notice: SignInCancelNotice): string {
  return notice.kind === SIGN_IN_KIND ? RECOVERY_SESSION_KEY : (SIGN_IN_EVENT_KIND_KEYS[notice.kind] ?? SIGN_IN_EVENT_KIND_FALLBACK_KEY);
}

export function cancelNoticeTimeKey(notice: SignInCancelNotice): string {
  return notice.kind === SIGN_IN_KIND ? SIGNED_IN_KEY : REQUESTED_KEY;
}
