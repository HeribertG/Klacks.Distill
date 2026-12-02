// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { hackerNewsUserNameErrorKey } from './hacker-news-user-name.helper';

describe('hackerNewsUserNameErrorKey', () => {
  it.each(['pg', 'Pg', 'a', 'tptacek', 'some_user-1', 'A'.repeat(32), '  pg  '])('accepts %j', (value) => {
    expect(hackerNewsUserNameErrorKey(value)).toBeNull();
  });

  it.each(['', '   '])('asks for a name when the field is empty (%j)', (value) => {
    expect(hackerNewsUserNameErrorKey(value)).toBe('hacker-news-add.error.name-empty');
  });

  it.each(['a b', 'pg@example.org', 'pg.x', 'ünter', 'p​g', 'A'.repeat(33), 'https://news.ycombinator.com/user?id=pg'])(
    'refuses the shape of %j before anything is sent',
    (value) => {
      expect(hackerNewsUserNameErrorKey(value)).toBe('hacker-news-add.error.name-invalid');
    },
  );
});
