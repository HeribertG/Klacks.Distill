// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The service keys a vault entry may carry, mirrored from the server's list (guarded by a server test): the services Distill
 * recognises in mail, then the chat kinds with a web password login. Labels come from the extension's translations.
 */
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
