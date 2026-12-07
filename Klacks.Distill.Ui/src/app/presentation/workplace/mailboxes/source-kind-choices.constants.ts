// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Which choice of the add dialog belongs to each source kind. The record is complete by type, so a new kind does not compile until
 * its add dialog is chosen here.
 */
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { AccountKindChoice } from './account-kind-dialog/account-kind-choice.type';

export const SOURCE_KIND_CHOICES: Readonly<Record<SourceKind, AccountKindChoice>> = {
  Imap: 'mail',
  Slack: 'slack',
  Telegram: 'telegram',
  WhatsApp: 'whatsapp',
  Signal: 'signal',
  Mastodon: 'mastodon',
  Misskey: 'misskey',
  HackerNews: 'hacker-news',
  Discourse: 'discourse',
};
