// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The vault's fixed words on the web page: the attribute the extension's content script reads on a note's open link, the service
 * keys a vault entry may carry (derived from the entry-host table of the services recognised in mail and from the chat kinds with
 * a web password login, a mirror of the extension's vault-service-keys.ts and the API's list), the key of each such chat platform, and
 * the one service verdict under which a mail note may name its service, and the file name the packed extension is saved under.
 */
import { SERVICE_ENTRY_HOSTS } from './service-entry-hosts.constants';
import { MessagePlatform } from '../models/shared/message-platform.type';
import { ServiceAuthenticity } from '../models/notes/service-authenticity.type';

export const VAULT_SERVICE_ATTRIBUTE = 'data-distill-vault-service';

export const VAULT_EXTENSION_FILE_NAME = 'distill-vault-extension.zip';

export const VAULT_CHAT_SERVICE_KEYS: ReadonlyMap<MessagePlatform, string> = new Map<MessagePlatform, string>([
  ['Slack', 'slack'],
  ['Mastodon', 'mastodon'],
  ['Misskey', 'misskey'],
  ['HackerNews', 'hackernews'],
  ['Discourse', 'discourse'],
]);

export const VAULT_SERVICE_KEYS: readonly string[] = [...SERVICE_ENTRY_HOSTS.keys(), ...VAULT_CHAT_SERVICE_KEYS.values()];

export const VAULT_TRUSTED_AUTHENTICITY: ServiceAuthenticity = 'Verified';
