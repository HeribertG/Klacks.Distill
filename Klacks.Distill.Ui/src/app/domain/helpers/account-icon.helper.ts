// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The icon an account is shown with: its own icon key when it is one of the known keys, otherwise the default of its kind
 * (the envelope for a mailbox, the forum icon for Hacker News and Discourse, the bubble with dots for any other chat source). The default is never stored.
 * @param iconKey - The icon key the API gives for the account; null when the owner chose none
 * @param kind - The kind of the account (Imap, Slack, ...)
 */
import { ACCOUNT_ICON_KEYS, DEFAULT_CHAT_ICON_KEY, DEFAULT_FORUM_ICON_KEY, DEFAULT_MAIL_ICON_KEY } from '../constants/account-icons.constants';
import { DISCOURSE_KIND, HACKER_NEWS_KIND, MAIL_KIND } from '../constants/source-kinds.constants';
import { AccountIconKey } from '../models/mailboxes/account-icon-key.type';
import { SourceKind } from '../models/mailboxes/source-kind.type';

export function isAccountIconKey(value: string | null | undefined): value is AccountIconKey {
  return ACCOUNT_ICON_KEYS.some((key) => key === value);
}

export function shownAccountIconKey(iconKey: string | null | undefined, kind: SourceKind): AccountIconKey {
  if (isAccountIconKey(iconKey)) return iconKey;
  if (kind === HACKER_NEWS_KIND || kind === DISCOURSE_KIND) return DEFAULT_FORUM_ICON_KEY;
  return kind === MAIL_KIND ? DEFAULT_MAIL_ICON_KEY : DEFAULT_CHAT_ICON_KEY;
}
