// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state of a source account in plain words, as an i18n key, one rule for every page that lists accounts, and whether
 * its last read attempt failed. A new sign-in comes first (for Slack: renew the key), then the last error: a warning (Slack
 * slowed the pass down, or its search is not allowed; a mailbox gave up one mail after three failed passes) gets its own
 * sentence, is nothing to fix and does not count as a failed attempt; a known value gets a plain sentence about the last
 * pass, from its own table for Slack, so a Slack account never reads a Microsoft or mail-server sentence; any other value,
 * also one a newer API sends, gets the one general sentence and only travels as small-print detail for support. A Telegram
 * account has its own table and its own sentence for a new sign-in; its flood wait, its time limit and an incomplete chat
 * list are warnings. A Hacker News account is a public profile: it never needs a new sign-in (the flag is ignored), has its own table for the
 * pass that could not read Hacker News or whose user name Hacker News no longer knows, and its time limit is a warning. A WhatsApp or Signal account (a linked device) has its own table (the helper program missing, refused, crashing or outdated, a temporary ban, its keys used elsewhere, the device removed on the phone) and its own sentence for a new link; a phone that has not opened Signal for a long time and a network that was not reachable for a while are warnings. A Discourse account has its own table (a forum that could not be read, a refused key) and its own sentence for a new sign-in; its rate limit and its time limit are warnings. A Misskey account has its own table (a server whose notifications could not be read, a refused token) and its own sentence for a new connection; its rate limit and its time limit are warnings (a failure of the chat part alone is never written). Then switched off, then never read, else fine.
 * @param account - The account as the API reports it
 */
import { DISCOURSE_KIND, HACKER_NEWS_KIND, MASTODON_KIND, MISSKEY_KIND, SLACK_KIND, TELEGRAM_KIND } from '../../domain/constants/source-kinds.constants';
import { isLinkedDeviceKind } from '../../domain/helpers/linked-device-network.helper';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import {
  DISABLED_KEY,
  DISCOURSE_LAST_ERROR_KEYS,
  DISCOURSE_NEEDS_SIGN_IN_KEY,
  HACKER_NEWS_LAST_ERROR_KEYS,
  KNOWN_LAST_ERROR_KEYS,
  LINKED_DEVICE_LAST_ERROR_KEYS,
  LINKED_DEVICE_NEEDS_LINK_KEY,
  MASTODON_LAST_ERROR_KEYS,
  MASTODON_NEEDS_TOKEN_KEY,
  MISSKEY_LAST_ERROR_KEYS,
  MISSKEY_NEEDS_SIGN_IN_KEY,
  NEEDS_SIGN_IN_KEY,
  NOT_READ_YET_KEY,
  OK_KEY,
  OTHER_LAST_ERROR_KEY,
  SLACK_LAST_ERROR_KEYS,
  SLACK_NEEDS_TOKEN_KEY,
  TELEGRAM_LAST_ERROR_KEYS,
  TELEGRAM_NEEDS_SIGN_IN_KEY,
  WARNING_LAST_ERROR_KEYS,
} from './mailbox-state-keys.constants';
import { MailboxState } from './mailbox-state.interface';

const knownKey = (keys: Readonly<Record<string, string>>, value: string): string | null => (Object.hasOwn(keys, value) ? keys[value] : null);

const lastErrorKeysOf = (account: SourceAccountSummary): Readonly<Record<string, string>> => {
  if (account.kind === SLACK_KIND) return SLACK_LAST_ERROR_KEYS;
  if (account.kind === MASTODON_KIND) return MASTODON_LAST_ERROR_KEYS;
  if (account.kind === HACKER_NEWS_KIND) return HACKER_NEWS_LAST_ERROR_KEYS;
  if (account.kind === DISCOURSE_KIND) return DISCOURSE_LAST_ERROR_KEYS;
  if (account.kind === MISSKEY_KIND) return MISSKEY_LAST_ERROR_KEYS;
  if (isLinkedDeviceKind(account.kind)) return LINKED_DEVICE_LAST_ERROR_KEYS;
  return account.kind === TELEGRAM_KIND ? TELEGRAM_LAST_ERROR_KEYS : KNOWN_LAST_ERROR_KEYS;
};

const needsSignInKeyOf = (account: SourceAccountSummary): string => {
  if (account.kind === SLACK_KIND) return SLACK_NEEDS_TOKEN_KEY;
  if (account.kind === MASTODON_KIND) return MASTODON_NEEDS_TOKEN_KEY;
  if (account.kind === DISCOURSE_KIND) return DISCOURSE_NEEDS_SIGN_IN_KEY;
  if (account.kind === MISSKEY_KIND) return MISSKEY_NEEDS_SIGN_IN_KEY;
  if (isLinkedDeviceKind(account.kind)) return LINKED_DEVICE_NEEDS_LINK_KEY;
  return account.kind === TELEGRAM_KIND ? TELEGRAM_NEEDS_SIGN_IN_KEY : NEEDS_SIGN_IN_KEY;
};

export function mailboxState(account: SourceAccountSummary): MailboxState {
  if (account.needsSignIn && account.kind !== HACKER_NEWS_KIND) return { key: needsSignInKeyOf(account), detail: null, needsAttention: true };
  if (account.lastError) {
    const warning = knownKey(WARNING_LAST_ERROR_KEYS, account.lastError);
    if (warning !== null) return { key: warning, detail: null, needsAttention: false };
    const known = knownKey(lastErrorKeysOf(account), account.lastError);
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
