// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The exact host of the entry page of every service Distill recognises in mail, keyed by service key: the hosts of the API's
 * KnownServices entry pages (docs/api.md, serviceEntryUrl). A verified service mail opens its service only on this host; a host
 * missing here only hides the service link, it never widens what the API sends.
 */
export const SERVICE_ENTRY_HOSTS: ReadonlyMap<string, string> = new Map<string, string>([
  ['github', 'github.com'],
  ['facebook', 'www.facebook.com'],
  ['instagram', 'www.instagram.com'],
  ['linkedin', 'www.linkedin.com'],
  ['reddit', 'www.reddit.com'],
  ['discord', 'discord.com'],
  ['tiktok', 'www.tiktok.com'],
  ['snapchat', 'www.snapchat.com'],
  ['quora', 'www.quora.com'],
  ['pinterest', 'www.pinterest.com'],
  ['tumblr', 'www.tumblr.com'],
  ['teams', 'teams.microsoft.com'],
]);
