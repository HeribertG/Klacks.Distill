// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Login addresses the manage page suggests when the owner picks a service. Only addresses whose final origin was checked on
 * 2026-12-07 are listed (see docs/channel-vault.md); for every other service the owner types the address. A suggestion can be changed.
 */
export const LOGIN_PRESETS: Readonly<Record<string, string>> = {
  github: 'https://github.com/login',
  instagram: 'https://www.instagram.com/accounts/login/',
  discord: 'https://discord.com/login',
  hackernews: 'https://news.ycombinator.com/login',
};
