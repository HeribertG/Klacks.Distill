// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { VAULT_CHAT_SERVICE_KEYS, VAULT_SERVICE_KEYS } from '../constants/vault.constants';
import { noteOf } from '../../testing/note.testing';
import { vaultServiceKeyOf } from './vault-service-key.helper';

describe('vaultServiceKeyOf', () => {
  it('pins the mirror of the extension\'s seventeen vault service keys', () => {
    expect([...VAULT_SERVICE_KEYS]).toEqual([
      'github',
      'facebook',
      'instagram',
      'linkedin',
      'reddit',
      'discord',
      'tiktok',
      'snapchat',
      'quora',
      'pinterest',
      'tumblr',
      'teams',
      'slack',
      'mastodon',
      'misskey',
      'hackernews',
      'discourse',
    ]);
  });

  it('pins the chat platforms with a web password login and their keys', () => {
    expect([...VAULT_CHAT_SERVICE_KEYS.entries()]).toEqual([
      ['Slack', 'slack'],
      ['Mastodon', 'mastodon'],
      ['Misskey', 'misskey'],
      ['HackerNews', 'hackernews'],
      ['Discourse', 'discourse'],
    ]);
  });

  it.each([
    ['Slack', 'slack'],
    ['Mastodon', 'mastodon'],
    ['Misskey', 'misskey'],
    ['HackerNews', 'hackernews'],
    ['Discourse', 'discourse'],
  ] as const)('gives a %s chat note the key %s', (platform, key) => {
    expect(vaultServiceKeyOf(noteOf({ platform, chatContext: 'Mention' }))).toBe(key);
  });

  it.each(['Telegram', 'WhatsApp', 'Signal'] as const)('gives a %s chat note no key: it has no web password login', (platform) => {
    expect(vaultServiceKeyOf(noteOf({ platform, chatContext: 'DirectMessage' }))).toBeNull();
  });

  it.each([
    ['Mail', 'github'],
    ['Instagram', 'instagram'],
    ['Teams', 'teams'],
  ] as const)('gives a verified service mail on the platform %s its service key %s', (platform, serviceKey) => {
    expect(vaultServiceKeyOf(noteOf({ platform, serviceKey, serviceAuthenticity: 'Verified' }))).toBe(serviceKey);
  });

  it.each([
    ['a forged service mail', noteOf({ serviceKey: 'instagram', serviceAuthenticity: 'Failed' })],
    ['a service mail without a verdict', noteOf({ serviceKey: 'instagram', serviceAuthenticity: null })],
    ['a service mail whose verdict is None', noteOf({ serviceKey: 'instagram', serviceAuthenticity: 'None' })],
    ['a verified mail with an unknown key', noteOf({ serviceKey: 'myspace', serviceAuthenticity: 'Verified' })],
    ['a verified mail without a key', noteOf({ serviceKey: null, serviceAuthenticity: 'Verified' })],
    ['a verified mail with an inherited object key', noteOf({ serviceKey: 'constructor', serviceAuthenticity: 'Verified' })],
    ['an ordinary mail', noteOf({})],
    ['a mail whose platform only names a service', noteOf({ platform: 'LinkedIn' })],
  ])('gives %s no key', (_name, note) => {
    expect(vaultServiceKeyOf(note)).toBeNull();
  });
});
