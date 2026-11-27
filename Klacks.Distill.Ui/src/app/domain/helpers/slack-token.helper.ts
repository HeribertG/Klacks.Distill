// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Check of a pasted Slack key before anything is sent, as an i18n key (null = fine): it must not be empty, and after the
 * spaces at its ends are removed (the API removes them as well) it must start with "xoxp-", the prefix of a user token. A
 * bot token, an app token or anything else that was pasted by mistake never leaves the browser.
 * @param token - The text of the key field
 */
import { SlackConstants } from '../constants/slack.constants';

const EMPTY_KEY = 'slack-token.error.empty';
const NOT_USER_TOKEN_KEY = 'slack-token.error.not-user-token';

export function slackTokenErrorKey(token: string): string | null {
  const trimmed = token.trim();
  if (trimmed === '') return EMPTY_KEY;
  return trimmed.startsWith(SlackConstants.USER_TOKEN_PREFIX) ? null : NOT_USER_TOKEN_KEY;
}
