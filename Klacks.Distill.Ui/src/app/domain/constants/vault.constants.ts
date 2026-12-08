// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The vault's fixed words on the web page: the attribute the extension's content script reads on a note's open link, the service
 * keys a vault entry may carry (mirror of the extension's vault-service-keys.ts and the API's list: the services recognised in
 * mail, then the chat kinds with a web password login), the key of each such chat platform, and the one service verdict under
 * which a mail note may name its service.
 */
import { MessagePlatform } from '../models/shared/message-platform.type';
import { ServiceAuthenticity } from '../models/notes/service-authenticity.type';

export const VAULT_SERVICE_ATTRIBUTE = 'data-distill-vault-service';

export const VAULT_SERVICE_KEYS: readonly string[] = [
  'github',
  'facebook',
  'instagram',
  'linkedin',
  'reddit',
  'discord',
  'tiktok',
  'snapchat',
  'quora',
  'pinterest',
  'tumblr',
  'teams',
  'slack',
  'mastodon',
  'misskey',
  'hackernews',
  'discourse',
];

export const VAULT_CHAT_SERVICE_KEYS: ReadonlyMap<MessagePlatform, string> = new Map<MessagePlatform, string>([
  ['Slack', 'slack'],
  ['Mastodon', 'mastodon'],
  ['Misskey', 'misskey'],
  ['HackerNews', 'hackernews'],
  ['Discourse', 'discourse'],
]);

export const VAULT_TRUSTED_AUTHENTICITY: ServiceAuthenticity = 'Verified';
