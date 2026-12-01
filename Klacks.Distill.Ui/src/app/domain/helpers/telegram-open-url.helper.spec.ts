// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { safeTelegramAppUrl, safeTelegramOpenUrl } from './telegram-open-url.helper';

describe('safeTelegramOpenUrl', () => {
  it('gives the message link of a supergroup as the API builds it', () => {
    expect(safeTelegramOpenUrl('https://t.me/c/1234567890/88')).toBe('https://t.me/c/1234567890/88');
    expect(safeTelegramOpenUrl('https://T.ME/c/1234567890/88')).toBe('https://t.me/c/1234567890/88');
  });

  it('gives no link when the note has none', () => {
    expect(safeTelegramOpenUrl(null)).toBeNull();
  });

  it.each([
    'http://t.me/c/1234567890/88',
    'https://t.me/c/1234567890/88?x=1',
    'https://t.me/c/1234567890/88#top',
    'https://user@t.me/c/1234567890/88',
    'https://t.me:8443/c/1234567890/88',
    'https://t.me.evil.example/c/1234567890/88',
    'https://evilt.me/c/1234567890/88',
    'https://telegram.me/c/1234567890/88',
    'https://t.me/username',
    'https://t.me/c/0/88',
    'https://t.me/c/1234567890/0',
    'https://t.me/c/-1001234567890/88',
    'https://t.me/c/1234567890/88/1',
    'https://t.me/c/1234567890/88/',
    'https://t.me/c/%31234567890/88',
    'https://t.me./c/1234567890/88',
    'https://www.t.me/c/1234567890/88',
    'https://t.me/s/channel/88',
    'https://t.me/c/12345678901234567890/88',
    'https://t.me/+41791234567',
    'tg://user?id=1',
    'javascript:alert(1)',
    'not a url',
  ])('refuses %j', (value) => {
    expect(safeTelegramOpenUrl(value)).toBeNull();
  });
});

describe('safeTelegramAppUrl', () => {
  it('gives the program address of a private chat as the API builds it', () => {
    expect(safeTelegramAppUrl('tg://user?id=8556787352')).toBe('tg://user?id=8556787352');
  });

  it('gives no link when the note has none', () => {
    expect(safeTelegramAppUrl(null)).toBeNull();
  });

  it.each([
    'tg://user?id=0',
    'tg://user?id=-5',
    'tg://user?id=012',
    'tg://user?id=12a',
    'tg://user?id=1234567890123456789012',
    'tg://user?id=12&x=1',
    'tg://user?id=12#top',
    'tg://resolve?domain=evil',
    'tg://user?id=',
    'tg://user',
    'TG://user?id=12',
    'https://t.me/c/1234567890/88',
    'javascript:alert(1)',
    ' tg://user?id=12',
    'tg://user?id=12\n',
  ])('refuses %s', (value) => {
    expect(safeTelegramAppUrl(value)).toBeNull();
  });
});
