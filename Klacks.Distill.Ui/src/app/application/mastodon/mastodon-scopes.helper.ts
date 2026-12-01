// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Picks the right names out of the body of a refused Mastodon key (412): only strings of the shape of a Mastodon scope name
 * (lower-case letters and underscores in parts joined by colons, such as read:notifications, profile or write:statuses, or
 * "other"), at most 40 characters, each once, at most 10, in the order of the answer. Anything else (a number, an object,
 * markup, a longer text) is left out, so no free text of the answer reaches the page. The API names its own fixed
 * vocabulary only; this check is the second line.
 * @param value - The missingScopes or writableScopes value of the answer body, of unknown shape
 */
import { MastodonConstants } from '../../domain/constants/mastodon.constants';

const SCOPE_NAME = /^[a-z][a-z_]*(?::[a-z_]+)*$/;

export function knownMastodonScopes(value: unknown): readonly string[] {
  if (!Array.isArray(value)) return [];
  const names: string[] = [];
  for (const entry of value) {
    if (typeof entry !== 'string' || entry.length > MastodonConstants.SCOPE_NAME_MAX_LENGTH || !SCOPE_NAME.test(entry)) continue;
    if (!names.includes(entry)) names.push(entry);
    if (names.length === MastodonConstants.MAX_SHOWN_SCOPES) break;
  }
  return names;
}
