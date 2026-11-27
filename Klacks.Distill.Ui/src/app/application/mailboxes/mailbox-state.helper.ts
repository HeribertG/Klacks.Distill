// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state of a source account in plain words, as an i18n key, one rule for every page that lists accounts, and whether
 * its last read attempt failed. A new sign-in comes first (for Slack: renew the key), then the last error: a warning (Slack
 * slowed the pass down, or its search is not allowed) gets its own sentence, is nothing to fix and does not count as a
 * failed attempt; a known value gets a plain sentence about the last pass, from its own table for Slack, so a Slack account
 * never reads a Microsoft or mail-server sentence; any other value, also one a newer API sends, gets the one general
 * sentence and only travels as small-print detail for support. Then switched off, then never read, else fine.
 * @param account - The account as the API reports it
 */
import { SLACK_KIND } from '../../domain/constants/source-kinds.constants';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import {
  DISABLED_KEY,
  KNOWN_LAST_ERROR_KEYS,
  NEEDS_SIGN_IN_KEY,
  NOT_READ_YET_KEY,
  OK_KEY,
  OTHER_LAST_ERROR_KEY,
  SLACK_LAST_ERROR_KEYS,
  SLACK_NEEDS_TOKEN_KEY,
  WARNING_LAST_ERROR_KEYS,
} from './mailbox-state-keys.constants';
import { MailboxState } from './mailbox-state.interface';

const knownKey = (keys: Readonly<Record<string, string>>, value: string): string | null => (Object.hasOwn(keys, value) ? keys[value] : null);

export function mailboxState(account: SourceAccountSummary): MailboxState {
  const slack = account.kind === SLACK_KIND;
  if (account.needsSignIn) return { key: slack ? SLACK_NEEDS_TOKEN_KEY : NEEDS_SIGN_IN_KEY, detail: null, needsAttention: true };
  if (account.lastError) {
    const warning = knownKey(WARNING_LAST_ERROR_KEYS, account.lastError);
    if (warning !== null) return { key: warning, detail: null, needsAttention: false };
    const known = knownKey(slack ? SLACK_LAST_ERROR_KEYS : KNOWN_LAST_ERROR_KEYS, account.lastError);
    return known !== null
      ? { key: known, detail: null, needsAttention: true }
      : { key: OTHER_LAST_ERROR_KEY, detail: account.lastError, needsAttention: true };
  }
  if (!account.isEnabled) return { key: DISABLED_KEY, detail: null, needsAttention: false };
  if (account.lastSyncUtc === null) return { key: NOT_READ_YET_KEY, detail: null, needsAttention: false };
  return { key: OK_KEY, detail: null, needsAttention: false };
}

export function lastAttemptFailed(account: SourceAccountSummary): boolean {
  return !!account.lastError && !Object.hasOwn(WARNING_LAST_ERROR_KEYS, account.lastError);
}
