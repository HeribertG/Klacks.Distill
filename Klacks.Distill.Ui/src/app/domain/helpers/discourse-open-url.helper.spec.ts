// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { safeDiscourseOpenUrl } from './discourse-open-url.helper';

const FORUM = 'forum.example';
const POST = 'https://forum.example/p/4711';

describe('safeDiscourseOpenUrl', () => {
  it('accepts the post link on the host of the forum, normalised as the URL parser returns it', () => {
    expect(safeDiscourseOpenUrl(POST, FORUM)).toBe(POST);
    expect(safeDiscourseOpenUrl('https://FORUM.example/p/1', FORUM)).toBe('https://forum.example/p/1');
    expect(safeDiscourseOpenUrl(POST, ' Forum.Example ')).toBe(POST);
  });

  it.each([
    ['null address', null],
    ['another host', 'https://evil.example/p/1'],
    ['a sub-domain of the forum', 'https://x.forum.example/p/1'],
    ['the forum as a sub-domain of another host', 'https://forum.example.evil.example/p/1'],
    ['a trailing dot', 'https://forum.example./p/1'],
    ['http', 'http://forum.example/p/1'],
    ['user info', 'https://anna@forum.example/p/1'],
    ['user info that names the forum, the host being another', 'https://forum.example@evil.example/p/1'],
    ['a port', 'https://forum.example:8443/p/1'],
    ['a query', 'https://forum.example/p/1?x=1'],
    ['a fragment', 'https://forum.example/p/1#top'],
    ['another path', 'https://forum.example/t/topic/1'],
    ['a longer path', 'https://forum.example/p/1/extra'],
    ['a trailing slash', 'https://forum.example/p/1/'],
    ['a post id with letters', 'https://forum.example/p/abc'],
    ['a post id with a leading zero', 'https://forum.example/p/01'],
    ['an empty post id', 'https://forum.example/p/'],
    ['an id of 19 digits', 'https://forum.example/p/1234567890123456789'],
    ['a script address', 'javascript:alert(1)'],
    ['text that is no address', 'not an address'],
  ])('refuses %s', (_name, address) => {
    expect(safeDiscourseOpenUrl(address, FORUM)).toBeNull();
  });

  it('accepts an id of 18 digits', () => {
    expect(safeDiscourseOpenUrl('https://forum.example/p/123456789012345678', FORUM)).toBe('https://forum.example/p/123456789012345678');
  });

  it.each([
    ['unknown', null],
    ['empty', ''],
    ['blank', '   '],
    ['one with a path', 'forum.example/path'],
    ['one with a port', 'forum.example:8443'],
    ['another host', 'other.example'],
    ['not a host', 'bad host'],
  ])('trusts nothing while the forum host is %s', (_name, host) => {
    expect(safeDiscourseOpenUrl(POST, host)).toBeNull();
  });
});
