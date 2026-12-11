// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n keys of one announced change, shared by the banner of the shell and the tile of the profile page: the name of what was
 * announced (the kind of the sign-in log) and the line that names when it may be done (a passkey added on the recovery way: from when it
 * counts as the owner's).
 * @param change - One announced change of GET /api/session/pending-changes
 */
import { SIGN_IN_EVENT_KIND_FALLBACK_KEY, SIGN_IN_EVENT_KIND_KEYS } from '../constants/sign-in-event-keys.constants';
import { PendingSecurityChange } from '../models/session/pending-security-change.interface';

const PASSKEY_ADDED_KIND = 'PasskeyAdded';
const EFFECTIVE_KEY = 'profile.pending-changes.effective';
const TRUSTED_FROM_KEY = 'profile.pending-changes.trusted-from';

export function pendingChangeKindKey(change: PendingSecurityChange): string {
  return SIGN_IN_EVENT_KIND_KEYS[change.kind] ?? SIGN_IN_EVENT_KIND_FALLBACK_KEY;
}

export function pendingChangeDetailKey(change: PendingSecurityChange): string {
  return change.kind === PASSKEY_ADDED_KIND ? TRUSTED_FROM_KEY : EFFECTIVE_KEY;
}
