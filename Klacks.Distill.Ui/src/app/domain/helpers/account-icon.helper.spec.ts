// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ACCOUNT_ICON_KEYS } from '../constants/account-icons.constants';
import { isAccountIconKey, shownAccountIconKey } from './account-icon.helper';

describe('account icon', () => {
  it('knows exactly the twelve keys the owner chose', () => {
    expect(ACCOUNT_ICON_KEYS.length).toBe(12);
    expect(ACCOUNT_ICON_KEYS.every((key) => isAccountIconKey(key))).toBe(true);
  });

  it.each([null, undefined, '', 'mail', 'toString', '__proto__'])('does not take %j as a key', (value) => {
    expect(isAccountIconKey(value)).toBe(false);
  });

  it('shows the own icon of an account', () => {
    expect(shownAccountIconKey('network-forum', 'Imap')).toBe('network-forum');
  });

  it('shows the envelope for a mailbox and the bubble with dots for a chat source when none is chosen or the key is unknown', () => {
    expect(shownAccountIconKey(null, 'Imap')).toBe('mail-envelope');
    expect(shownAccountIconKey('rocket', 'Imap')).toBe('mail-envelope');
    expect(shownAccountIconKey(null, 'Slack')).toBe('chat-dots');
  });

  it('shows the forum icon for a Discourse account when none is chosen, and the chosen one when there is one', () => {
    expect(shownAccountIconKey(null, 'Discourse')).toBe('network-forum');
    expect(shownAccountIconKey('rocket', 'Discourse')).toBe('network-forum');
    expect(shownAccountIconKey('chat-smile', 'Discourse')).toBe('chat-smile');
  });

  it('shows the forum icon for a Hacker News account when none is chosen, and the chosen one when there is one', () => {
    expect(shownAccountIconKey(null, 'HackerNews')).toBe('network-forum');
    expect(shownAccountIconKey('rocket', 'HackerNews')).toBe('network-forum');
    expect(shownAccountIconKey('chat-smile', 'HackerNews')).toBe('chat-smile');
  });
});
