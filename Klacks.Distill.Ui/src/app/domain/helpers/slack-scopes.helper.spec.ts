// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SLACK_USER_SCOPES } from '../constants/slack-user-scopes.constants';
import { knownSlackScopes } from './slack-scopes.helper';

describe('knownSlackScopes', () => {
  it('pins the eight user scopes of the Slack app manifest, in its order', () => {
    expect([...SLACK_USER_SCOPES]).toEqual([
      'im:read',
      'im:history',
      'mpim:read',
      'mpim:history',
      'channels:history',
      'groups:history',
      'search:read',
      'users:read',
    ]);
  });

  it('keeps the known scope names in the order of the manifest, each once', () => {
    expect(knownSlackScopes(['users:read', 'im:history', 'im:history'])).toEqual(['im:history', 'users:read']);
  });

  it('drops every value that is not a known scope name, also markup, numbers, objects and write scopes', () => {
    expect(knownSlackScopes(['<b>x</b>', 3, null, { name: 'im:read' }, 'chat:write', ' im:read', 'IM:READ', 'search:read'])).toEqual(['search:read']);
  });

  it.each([null, undefined, 'im:read', 42, { missingScopes: ['im:read'] }])('gives no name for a value that is not a list (%j)', (value) => {
    expect(knownSlackScopes(value)).toEqual([]);
  });
});
