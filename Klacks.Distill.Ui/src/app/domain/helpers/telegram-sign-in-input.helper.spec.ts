// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  normalizedTelegramCode,
  normalizedTelegramPhone,
  telegramApiHashErrorKey,
  telegramApiIdErrorKey,
  telegramPasswordErrorKey,
} from './telegram-sign-in-input.helper';

const API_ID_INVALID = 'telegram-sign-in.entry.api-id-invalid';
const API_HASH_INVALID = 'telegram-sign-in.entry.api-hash-invalid';
const PASSWORD_EMPTY = 'telegram-sign-in.password.empty';
const HASH = '0123456789abcdef0123456789abcdef';

describe('telegram sign-in input', () => {
  describe('telegramApiIdErrorKey', () => {
    it.each(['1', '12345678', ' 2040 ', '2147483647'])('accepts %j', (value) => {
      expect(telegramApiIdErrorKey(value)).toBeNull();
    });

    it.each(['', ' ', '0', '00', '2147483648', '9999999999', '12345678901', '12a', '-5', '1.5', '1 2'])('refuses %j', (value) => {
      expect(telegramApiIdErrorKey(value)).toBe(API_ID_INVALID);
    });
  });

  describe('telegramApiHashErrorKey', () => {
    it('accepts 32 characters 0-9 and a-f, also with spaces around', () => {
      expect(telegramApiHashErrorKey(HASH)).toBeNull();
      expect(telegramApiHashErrorKey(` ${HASH} `)).toBeNull();
    });

    it.each(['', HASH.slice(1), `${HASH}0`, HASH.toUpperCase(), `${HASH.slice(1)}g`, `${HASH.slice(0, 16)} ${HASH.slice(17)}`])(
      'refuses %j, and never changes the letter case of the secret',
      (value) => {
        expect(telegramApiHashErrorKey(value)).toBe(API_HASH_INVALID);
      },
    );
  });

  describe('normalizedTelegramPhone', () => {
    it.each([
      ['+41 79 123 45 67', '+41791234567'],
      ['+41-79-123-45-67', '+41791234567'],
      ['+41 (0)79', null],
      ['0041 79 123 45 67', '+41791234567'],
      ['+1 (555) 010.2030', '+15550102030'],
      ['+49/30/1234567', '+49301234567'],
      ['+12345678', '+12345678'],
      ['+123456789012345', '+123456789012345'],
    ])('makes %j into %j', (value, expected) => {
      expect(normalizedTelegramPhone(value)).toBe(expected);
    });

    it.each(['', '+', '079 123 45 67', '+1234567', '+1234567890123456', '+41 79 abc', '++41791234567', '41791234567'])(
      'refuses %j',
      (value) => {
        expect(normalizedTelegramPhone(value)).toBeNull();
      },
    );

    it('always gives a value that passes the pattern of the API', () => {
      const apiPattern = /^\+(?:[0-9] ?){7,14}[0-9]$/;
      for (const value of ['+41 79 123 45 67', '0041791234567', '+1 (555) 010-2030']) {
        expect(apiPattern.test(normalizedTelegramPhone(value) ?? '')).toBe(true);
      }
    });
  });

  describe('normalizedTelegramCode', () => {
    it.each([
      ['12345', '12345'],
      [' 12 345 ', '12345'],
      ['12-345', '12345'],
      ['1', '1'],
      ['1234567890', '1234567890'],
    ])('makes %j into %j', (value, expected) => {
      expect(normalizedTelegramCode(value)).toBe(expected);
    });

    it.each(['', '   ', '12345678901', '12a45', '١٢٣٤٥'])('refuses %j, so an empty code never asks Telegram for a resend', (value) => {
      expect(normalizedTelegramCode(value)).toBeNull();
    });
  });

  describe('telegramPasswordErrorKey', () => {
    it('accepts 1 to 256 characters and never trims, because spaces can belong to a password', () => {
      expect(telegramPasswordErrorKey('x')).toBeNull();
      expect(telegramPasswordErrorKey(' secret with spaces ')).toBeNull();
      expect(telegramPasswordErrorKey('a'.repeat(256))).toBeNull();
    });

    it('refuses an empty password, one of white space only (the API answers 400) and one over 256 characters', () => {
      expect(telegramPasswordErrorKey('')).toBe(PASSWORD_EMPTY);
      expect(telegramPasswordErrorKey('   ')).toBe(PASSWORD_EMPTY);
      expect(telegramPasswordErrorKey('\t\n')).toBe(PASSWORD_EMPTY);
      expect(telegramPasswordErrorKey('a'.repeat(257))).toBe(PASSWORD_EMPTY);
    });
  });
});
