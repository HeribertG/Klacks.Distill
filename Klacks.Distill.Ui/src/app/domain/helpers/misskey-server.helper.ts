// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Check of the server a Misskey account is made for, before anything is sent, as an i18n key (null = fine). The rule is the one of
 * the API and the same as for a Mastodon instance and a Discourse forum (a bare host name or an https address of it, no port, path,
 * query, user info, IP address, single-label name or reserved suffix), so the check is the Mastodon one and only the sentences are
 * the server's own. The API checks again and remains the authority; the text is never repeated in a message.
 * @param text - The text of the server field
 */
import { mastodonInstanceErrorKey } from './mastodon-instance.helper';

const SERVER_ERROR_KEYS: Readonly<Record<string, string>> = {
  'mastodon-add.error.instance-empty': 'misskey-add.error.server-empty',
  'mastodon-add.error.instance-invalid': 'misskey-add.error.server-invalid',
  'mastodon-add.error.instance-scheme': 'misskey-add.error.server-scheme',
  'mastodon-add.error.instance-extra': 'misskey-add.error.server-extra',
  'mastodon-add.error.instance-port': 'misskey-add.error.server-port',
  'mastodon-add.error.instance-ip': 'misskey-add.error.server-ip',
  'mastodon-add.error.instance-single-label': 'misskey-add.error.server-single-label',
  'mastodon-add.error.instance-reserved': 'misskey-add.error.server-reserved',
};
const GENERAL_KEY = 'misskey-add.error.server-invalid';

export function misskeyServerErrorKey(text: string): string | null {
  const problem = mastodonInstanceErrorKey(text);
  if (problem === null) return null;
  return Object.hasOwn(SERVER_ERROR_KEYS, problem) ? SERVER_ERROR_KEYS[problem] : GENERAL_KEY;
}
