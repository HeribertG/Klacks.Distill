// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { safeHackerNewsOpenUrl } from './hacker-news-open-url.helper';

const REPLY = 'https://news.ycombinator.com/item?id=2921983';

describe('safeHackerNewsOpenUrl', () => {
  it('accepts exactly the link of a reply on news.ycombinator.com', () => {
    expect(safeHackerNewsOpenUrl(REPLY)).toBe(REPLY);
    expect(safeHackerNewsOpenUrl('https://NEWS.ycombinator.com/item?id=1')).toBe('https://news.ycombinator.com/item?id=1');
  });

  it.each([
    null,
    '',
    'not a url',
    'http://news.ycombinator.com/item?id=2921983',
    'https://news.ycombinator.com:8443/item?id=2921983',
    'https://user:pw@news.ycombinator.com/item?id=2921983',
    'https://news.ycombinator.com.evil.example/item?id=2921983',
    'https://ycombinator.com/item?id=2921983',
    'https://hacker-news.firebaseio.com/v0/item/2921983.json',
    'https://news.ycombinator.com/item?id=2921983#x',
    'https://news.ycombinator.com/item?id=2921983&goto=x',
    'https://news.ycombinator.com/item?id=2921983&',
    'https://news.ycombinator.com/item?id=2921983&id=2',
    'https://news.ycombinator.com/item?',
    'https://news.ycombinator.com/item?id=abc',
    'https://news.ycombinator.com/item?id=',
    'https://news.ycombinator.com/item?id=0123',
    'https://news.ycombinator.com/item?id=1234567890123456789',
    'https://news.ycombinator.com/user?id=2921983',
    'https://news.ycombinator.com/item/2921983',
    'javascript:alert(1)',
  ])('refuses %j', (value) => {
    expect(safeHackerNewsOpenUrl(value)).toBeNull();
  });
});
