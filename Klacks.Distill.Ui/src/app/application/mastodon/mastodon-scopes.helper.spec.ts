// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { knownMastodonScopes } from './mastodon-scopes.helper';

describe('knownMastodonScopes', () => {
  it('keeps names of the shape of a scope, each once, in the order of the answer', () => {
    expect(knownMastodonScopes(['read:notifications', 'profile', 'write:statuses', 'profile', 'admin:read:accounts', 'follow', 'other'])).toEqual([
      'read:notifications',
      'profile',
      'write:statuses',
      'admin:read:accounts',
      'follow',
      'other',
    ]);
  });

  it('drops free text, markup, numbers, objects and overlong names', () => {
    expect(knownMastodonScopes(['<img src=x onerror=alert(1)>', 'Read:Notifications', 'write statuses', 7, null, {}, ['x'], 'a'.repeat(41), '', ':x', 'x:', 'write:statuses'])).toEqual(['write:statuses']);
  });

  it('shows at most ten names', () => {
    const many = Array.from({ length: 15 }, (_, index) => `scope_${String.fromCharCode(97 + index)}`);

    expect(knownMastodonScopes(many)).toEqual(many.slice(0, 10));
  });

  it.each([null, undefined, 'read:notifications', 5, { 0: 'profile' }])('gives nothing for a value that is no list (%j)', (value) => {
    expect(knownMastodonScopes(value)).toEqual([]);
  });
});
