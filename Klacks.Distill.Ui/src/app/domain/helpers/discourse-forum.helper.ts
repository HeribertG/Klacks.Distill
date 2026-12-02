// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Check of the forum a Discourse account is made for, before anything is sent, as an i18n key (null = fine). The rule is the one of
 * the API and the same as for a Mastodon instance (a bare host name or an https address of it, no port, path, query, user info,
 * IP address, single-label name or reserved suffix, so a forum in a sub-folder is refused too), so the check is the Mastodon one and
 * only the sentences are the forum's own. The API checks again and remains the authority; the text is never repeated in a message.
 * @param text - The text of the forum field
 */
import { mastodonInstanceErrorKey } from './mastodon-instance.helper';

const FORUM_ERROR_KEYS: Readonly<Record<string, string>> = {
  'mastodon-add.error.instance-empty': 'discourse-add.error.forum-empty',
  'mastodon-add.error.instance-invalid': 'discourse-add.error.forum-invalid',
  'mastodon-add.error.instance-scheme': 'discourse-add.error.forum-scheme',
  'mastodon-add.error.instance-extra': 'discourse-add.error.forum-extra',
  'mastodon-add.error.instance-port': 'discourse-add.error.forum-port',
  'mastodon-add.error.instance-ip': 'discourse-add.error.forum-ip',
  'mastodon-add.error.instance-single-label': 'discourse-add.error.forum-single-label',
  'mastodon-add.error.instance-reserved': 'discourse-add.error.forum-reserved',
};
const GENERAL_KEY = 'discourse-add.error.forum-invalid';

export function discourseForumErrorKey(text: string): string | null {
  const problem = mastodonInstanceErrorKey(text);
  if (problem === null) return null;
  return Object.hasOwn(FORUM_ERROR_KEYS, problem) ? FORUM_ERROR_KEYS[problem] : GENERAL_KEY;
}
