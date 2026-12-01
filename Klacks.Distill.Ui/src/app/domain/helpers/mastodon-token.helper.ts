// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Check of a pasted Mastodon access token before anything is sent, as an i18n key (null = fine): it must not be empty, and after
 * the spaces at its ends are removed (the API removes them as well) it must have 16 to 200 characters, all of them visible
 * ASCII (no space, tab, line break, no-break space, control or invisible character inside). A text that was broken while
 * copying or pasted by mistake never leaves the browser, and the message never repeats it.
 * @param token - The text of the key field
 */
import { MastodonConstants } from '../constants/mastodon.constants';

const EMPTY_KEY = 'mastodon-token.error.empty';
const LENGTH_KEY = 'mastodon-token.error.length';
const HIDDEN_CHARACTERS_KEY = 'mastodon-token.error.hidden-characters';
const VISIBLE_ASCII = /^[\x21-\x7E]+$/;

export function mastodonTokenErrorKey(token: string): string | null {
  const trimmed = token.trim();
  if (trimmed === '') return EMPTY_KEY;
  if (!VISIBLE_ASCII.test(trimmed)) return HIDDEN_CHARACTERS_KEY;
  return trimmed.length >= MastodonConstants.TOKEN_MIN_LENGTH && trimmed.length <= MastodonConstants.TOKEN_MAX_LENGTH ? null : LENGTH_KEY;
}
