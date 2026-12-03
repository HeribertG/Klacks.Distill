// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { safeBotDeepLink } from './safe-bot-deep-link.helper';

describe('safeBotDeepLink', () => {
  it('accepts exactly the link to the bot with the start code', () => {
    expect(safeBotDeepLink('https://t.me/my_distill_bot?start=AbC-12_x')).toBe('https://t.me/my_distill_bot?start=AbC-12_x');
  });

  it.each([
    null,
    '',
    'not a link',
    'http://t.me/my_distill_bot?start=abc',
    'javascript:alert(1)',
    'tg://resolve?domain=my_distill_bot&start=abc',
    'https://t.me.evil.example/my_distill_bot?start=abc',
    'https://evil.example/my_distill_bot?start=abc',
    'https://user:pw@t.me/my_distill_bot?start=abc',
    'https://t.me:8443/my_distill_bot?start=abc',
    'https://t.me/my_distill_bot?start=abc#x',
    'https://t.me/my_distill_bot?start=abc&other=1',
    'https://t.me/my_distill_bot?other=abc',
    'https://t.me/my_distill_bot',
    'https://t.me/my_distill_bot/extra?start=abc',
    'https://t.me/bot?start=abc',
    'https://t.me/my_distill_bot?start=',
  ])('refuses %s', (value) => {
    expect(safeBotDeepLink(value)).toBeNull();
  });
});
