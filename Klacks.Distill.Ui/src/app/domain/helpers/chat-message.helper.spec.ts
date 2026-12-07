// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isChatMessage } from './chat-message.helper';

describe('isChatMessage', () => {
  it('is false for a mail without chat context', () => {
    expect(isChatMessage('Mail', null)).toBe(false);
  });

  it('is true for every Slack row, also one without a chat context', () => {
    expect(isChatMessage('Slack', null)).toBe(true);
    expect(isChatMessage('Slack', 'Mention')).toBe(true);
  });

  it('is true for every Telegram row, also one without a chat context', () => {
    expect(isChatMessage('Telegram', null)).toBe(true);
    expect(isChatMessage('Telegram', 'Reply')).toBe(true);
  });

  it('is true for any row that carries a chat context, whatever its platform', () => {
    expect(isChatMessage('Mail', 'DirectMessage')).toBe(true);
  });

  it.each(['LinkedIn', 'Reddit', 'Discord', 'TikTok', 'Snapchat', 'Quora', 'Pinterest', 'Tumblr', 'Teams', 'Facebook', 'Instagram'] as const)('is false for %s without a chat context', (platform) => {
    expect(isChatMessage(platform, null)).toBe(false);
  });
});
