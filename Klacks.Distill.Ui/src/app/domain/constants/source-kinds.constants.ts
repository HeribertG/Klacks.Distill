// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceAuthKind } from '../models/mailboxes/source-auth-kind.type';
import { SourceKind } from '../models/mailboxes/source-kind.type';
import { SourceProcessingMode } from '../models/mailboxes/source-processing-mode.type';

export const MAIL_KIND: SourceKind = 'Imap';
export const SLACK_KIND: SourceKind = 'Slack';
export const TELEGRAM_KIND: SourceKind = 'Telegram';
export const WHATSAPP_KIND: SourceKind = 'WhatsApp';
export const SIGNAL_KIND: SourceKind = 'Signal';
export const LINKED_DEVICE_KINDS: readonly SourceKind[] = [WHATSAPP_KIND, SIGNAL_KIND];
export const READ_STATE_KINDS: readonly SourceKind[] = [MAIL_KIND, SLACK_KIND, TELEGRAM_KIND];
export const MASTODON_KIND: SourceKind = 'Mastodon';
export const HACKER_NEWS_KIND: SourceKind = 'HackerNews';
export const DISCOURSE_KIND: SourceKind = 'Discourse';
export const MISSKEY_KIND: SourceKind = 'Misskey';
export const DISTILL_MODE: SourceProcessingMode = 'Distill';
export const NOTIFY_ONLY_MODE: SourceProcessingMode = 'NotifyOnly';
export const MICROSOFT_AUTH_KIND: SourceAuthKind = 'MicrosoftOAuth';
