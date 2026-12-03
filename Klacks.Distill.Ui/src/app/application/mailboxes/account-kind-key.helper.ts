// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The kind and sign-in of a source account in plain words, as an i18n key, one rule for every page that lists accounts:
 * Slack, Telegram, WhatsApp, Signal, Mastodon, Hacker News, Discourse, Misskey, a mailbox with the Microsoft sign-in, a mailbox with a password, or, for a kind a newer API may send, a neutral
 * "unknown kind of account" (such an account is never taken for a mailbox).
 * @param account - The account as the API reports it
 */
import { DISCOURSE_KIND, HACKER_NEWS_KIND, MAIL_KIND, MASTODON_KIND, MICROSOFT_AUTH_KIND, MISSKEY_KIND, SIGNAL_KIND, SLACK_KIND, TELEGRAM_KIND, WHATSAPP_KIND } from '../../domain/constants/source-kinds.constants';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import {
  DISCOURSE_KIND_KEY,
  HACKER_NEWS_KIND_KEY,
  MASTODON_KIND_KEY,
  MICROSOFT_SIGN_IN_KEY,
  MISSKEY_KIND_KEY,
  PASSWORD_SIGN_IN_KEY,
  SIGNAL_KIND_KEY,
  SLACK_KIND_KEY,
  TELEGRAM_KIND_KEY,
  UNKNOWN_KIND_KEY,
  WHATSAPP_KIND_KEY,
} from './account-kind-keys.constants';

export function accountKindKey(account: SourceAccountSummary): string {
  if (account.kind === SLACK_KIND) return SLACK_KIND_KEY;
  if (account.kind === TELEGRAM_KIND) return TELEGRAM_KIND_KEY;
  if (account.kind === WHATSAPP_KIND) return WHATSAPP_KIND_KEY;
  if (account.kind === SIGNAL_KIND) return SIGNAL_KIND_KEY;
  if (account.kind === MASTODON_KIND) return MASTODON_KIND_KEY;
  if (account.kind === HACKER_NEWS_KIND) return HACKER_NEWS_KIND_KEY;
  if (account.kind === DISCOURSE_KIND) return DISCOURSE_KIND_KEY;
  if (account.kind === MISSKEY_KIND) return MISSKEY_KIND_KEY;
  if (account.kind !== MAIL_KIND) return UNKNOWN_KIND_KEY;
  return account.authKind === MICROSOFT_AUTH_KIND ? MICROSOFT_SIGN_IN_KEY : PASSWORD_SIGN_IN_KEY;
}
