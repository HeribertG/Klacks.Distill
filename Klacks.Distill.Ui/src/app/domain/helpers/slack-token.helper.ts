// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Check of a pasted Slack key before anything is sent, as an i18n key (null = fine): it must not be empty, and after the
 * spaces at its ends are removed (the API removes them as well) it must start with "xoxp-", the prefix of a user token, and
 * consist of visible ASCII characters only (no space, tab, line break, no-break space, control or invisible character
 * inside). A bot token, an app token, a key that was broken while copying or anything else that was pasted by mistake never
 * leaves the browser, and the message never repeats it.
 * @param token - The text of the key field
 */
import { SlackConstants } from '../constants/slack.constants';

const EMPTY_KEY = 'slack-token.error.empty';
const NOT_USER_TOKEN_KEY = 'slack-token.error.not-user-token';
const HIDDEN_CHARACTERS_KEY = 'slack-token.error.hidden-characters';
const VISIBLE_ASCII = /^[\x21-\x7E]+$/;

export function slackTokenErrorKey(token: string): string | null {
  const trimmed = token.trim();
  if (trimmed === '') return EMPTY_KEY;
  if (!trimmed.startsWith(SlackConstants.USER_TOKEN_PREFIX)) return NOT_USER_TOKEN_KEY;
  return VISIBLE_ASCII.test(trimmed) ? null : HIDDEN_CHARACTERS_KEY;
}
