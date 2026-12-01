// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { safeMastodonOpenUrl } from './mastodon-open-url.helper';

const INSTANCE = 'mastodon.example';
const POST = 'https://mastodon.example/web/statuses/112233445566778899';

describe('safeMastodonOpenUrl', () => {
  it('accepts the post link on the host of the instance, normalised as the URL parser returns it', () => {
    expect(safeMastodonOpenUrl(POST, INSTANCE)).toBe(POST);
    expect(safeMastodonOpenUrl('https://MASTODON.example/web/statuses/1', INSTANCE)).toBe('https://mastodon.example/web/statuses/1');
    expect(safeMastodonOpenUrl(POST, ' Mastodon.Example ')).toBe(POST);
  });

  it.each([
    ['null address', null],
    ['another host', 'https://evil.example/web/statuses/1'],
    ['a sub-domain of the instance', 'https://x.mastodon.example/web/statuses/1'],
    ['the instance as a sub-domain of another host', 'https://mastodon.example.evil.example/web/statuses/1'],
    ['a trailing dot', 'https://mastodon.example./web/statuses/1'],
    ['http', 'http://mastodon.example/web/statuses/1'],
    ['user info', 'https://anna@mastodon.example/web/statuses/1'],
    ['user info that names the instance, the host being another', 'https://mastodon.example@evil.example/web/statuses/1'],
    ['a port', 'https://mastodon.example:8443/web/statuses/1'],
    ['a query', 'https://mastodon.example/web/statuses/1?x=1'],
    ['a fragment', 'https://mastodon.example/web/statuses/1#top'],
    ['another path', 'https://mastodon.example/@anna/1'],
    ['a longer path', 'https://mastodon.example/web/statuses/1/reblogs'],
    ['a trailing slash', 'https://mastodon.example/web/statuses/1/'],
    ['a status id with letters', 'https://mastodon.example/web/statuses/abc'],
    ['an empty status id', 'https://mastodon.example/web/statuses/'],
    ['an id of 25 digits', 'https://mastodon.example/web/statuses/1234567890123456789012345'],
    ['a script address', 'javascript:alert(1)'],
    ['text that is no address', 'not an address'],
  ])('refuses %s', (_name, address) => {
    expect(safeMastodonOpenUrl(address, INSTANCE)).toBeNull();
  });

  it.each([
    ['unknown', null],
    ['empty', ''],
    ['blank', '   '],
    ['one with a path', 'mastodon.example/path'],
    ['one with a port', 'mastodon.example:8443'],
    ['another host', 'other.example'],
    ['not a host', 'bad host'],
  ])('trusts nothing while the instance host is %s', (_name, host) => {
    expect(safeMastodonOpenUrl(POST, host)).toBeNull();
  });
});
