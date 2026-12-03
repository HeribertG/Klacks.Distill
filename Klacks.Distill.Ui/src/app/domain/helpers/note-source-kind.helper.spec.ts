// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { noteSourceKind } from './note-source-kind.helper';

describe('noteSourceKind', () => {
  it.each([
    ['Mastodon', 'Mention', 'Mastodon'],
    ['Mastodon', 'DirectMessage', 'Mastodon'],
    ['HackerNews', 'Reply', 'HackerNews'],
    ['Discourse', 'Mention', 'Discourse'],
    ['Discourse', 'DirectMessage', 'Discourse'],
    ['Misskey', 'Mention', 'Misskey'],
    ['Misskey', 'DirectMessage', 'Misskey'],
    ['Slack', 'DirectMessage', 'Slack'],
    ['Telegram', 'Reply', 'Slack'],
    ['Mail', null, 'Imap'],
    ['LinkedIn', null, 'Imap'],
  ] as const)('gives a %s note with the context %s the kind %s', (platform, context, kind) => {
    expect(noteSourceKind(platform, context)).toBe(kind);
  });
});
