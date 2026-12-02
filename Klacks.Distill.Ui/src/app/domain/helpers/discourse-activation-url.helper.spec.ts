// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { forumHostOf, safeDiscourseActivationUrl } from './discourse-activation-url.helper';

const LINK = 'https://forum.example/user-api-key/activate';
const WITH_REQUEST = 'https://forum.example/user-api-key/activate?request=Ab3-_9xZ';

describe('safeDiscourseActivationUrl', () => {
  it('accepts the link of the forum that was typed, as host or as https address, with or without the request', () => {
    expect(safeDiscourseActivationUrl(LINK, 'forum.example')).toBe(LINK);
    expect(safeDiscourseActivationUrl(WITH_REQUEST, 'https://Forum.Example/')).toBe(WITH_REQUEST);
    expect(safeDiscourseActivationUrl(LINK, '  forum.example  ')).toBe(LINK);
  });

  it.each([
    ['another host', 'https://evil.example/user-api-key/activate'],
    ['a sub-domain of the forum', 'https://x.forum.example/user-api-key/activate'],
    ['the forum as a sub-domain of another host', 'https://forum.example.evil.example/user-api-key/activate'],
    ['http', 'http://forum.example/user-api-key/activate'],
    ['user info', 'https://anna@forum.example/user-api-key/activate'],
    ['a port', 'https://forum.example:8443/user-api-key/activate'],
    ['a fragment', 'https://forum.example/user-api-key/activate#x'],
    ['another path', 'https://forum.example/login'],
    ['a longer path', 'https://forum.example/user-api-key/activate/more'],
    ['a trailing slash', 'https://forum.example/user-api-key/activate/'],
    ['another query', 'https://forum.example/user-api-key/activate?next=https://evil.example'],
    ['a request of the wrong length', 'https://forum.example/user-api-key/activate?request=abc'],
    ['a request with a forbidden character', 'https://forum.example/user-api-key/activate?request=Ab3 -_9x'],
    ['a second parameter', 'https://forum.example/user-api-key/activate?request=Ab3-_9xZ&x=1'],
    ['an empty request', 'https://forum.example/user-api-key/activate?request='],
    ['a script address', 'javascript:alert(1)'],
    ['text that is no address', 'not an address'],
  ])('refuses %s', (_name, address) => {
    expect(safeDiscourseActivationUrl(address, 'forum.example')).toBeNull();
  });

  it.each([null, '', '   ', 'other.example', 'bad host', 'http://forum.example'])('trusts nothing while the forum is %j', (forum) => {
    expect(safeDiscourseActivationUrl(LINK, forum)).toBeNull();
  });
});

describe('forumHostOf', () => {
  it('gives the lower-case host of a typed host or https address', () => {
    expect(forumHostOf('Forum.Example')).toBe('forum.example');
    expect(forumHostOf('https://Forum.Example/')).toBe('forum.example');
  });

  it.each([null, '', '   ', 'http://forum.example', 'bad host'])('gives nothing for %j', (forum) => {
    expect(forumHostOf(forum)).toBeNull();
  });
});
