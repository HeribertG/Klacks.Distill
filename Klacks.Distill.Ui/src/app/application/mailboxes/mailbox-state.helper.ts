// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state of a mailbox in plain words, as an i18n key, one rule for every page that lists mailboxes. A new sign-in comes
 * first, then the last error (the sign-in values and the exception type names a pass most often stores, such as an
 * unreachable server or a failed sign-in, get a plain sentence about the last pass, worded apart from the result of a
 * connection test that may stand next to it; any other value only travels as small-print detail for support), then
 * switched off, then never read, else fine.
 * @param account - The mailbox as the API reports it
 */
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import {
  DISABLED_KEY,
  KNOWN_LAST_ERROR_KEYS,
  NEEDS_SIGN_IN_KEY,
  NOT_READ_YET_KEY,
  OK_KEY,
  OTHER_LAST_ERROR_KEY,
} from './mailbox-state-keys.constants';
import { MailboxState } from './mailbox-state.interface';

export function mailboxState(account: SourceAccountSummary): MailboxState {
  if (account.needsSignIn) return { key: NEEDS_SIGN_IN_KEY, detail: null, needsAttention: true };
  if (account.lastError) {
    const known = Object.hasOwn(KNOWN_LAST_ERROR_KEYS, account.lastError) ? KNOWN_LAST_ERROR_KEYS[account.lastError] : null;
    return known
      ? { key: known, detail: null, needsAttention: true }
      : { key: OTHER_LAST_ERROR_KEY, detail: account.lastError, needsAttention: true };
  }
  if (!account.isEnabled) return { key: DISABLED_KEY, detail: null, needsAttention: false };
  if (account.lastSyncUtc === null) return { key: NOT_READ_YET_KEY, detail: null, needsAttention: false };
  return { key: OK_KEY, detail: null, needsAttention: false };
}
