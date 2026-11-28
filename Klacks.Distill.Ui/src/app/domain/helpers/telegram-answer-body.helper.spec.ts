// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  isTelegramSignInCompleted,
  isTelegramSignInStarted,
  resendAfterSecondsOf,
  telegramRefusalKindOf,
  telegramSignInIdOf,
} from './telegram-answer-body.helper';

describe('telegram answer bodies', () => {
  it('recognises a started sign-in, also with a delivery this UI does not know or without a resend wait', () => {
    expect(isTelegramSignInStarted({ signInId: 's-1', codeDelivery: 'App', expiresUtc: '2026-11-28T10:10:00Z', resendAfterSeconds: 60 })).toBe(true);
    expect(isTelegramSignInStarted({ signInId: 's-1', codeDelivery: 'Fragment', expiresUtc: '2026-11-28T10:10:00Z', resendAfterSeconds: 60 })).toBe(true);
    expect(isTelegramSignInStarted({ signInId: 's-1', codeDelivery: 'App', expiresUtc: '2026-11-28T10:10:00Z' })).toBe(true);
  });

  it.each([
    [{ resendAfterSeconds: 60 }, 60],
    [{ resendAfterSeconds: 45 }, 45],
    [{ resendAfterSeconds: 0 }, 0],
    [{ resendAfterSeconds: 3600 }, 3600],
    [{ signInId: 's-1', codeDelivery: 'App', expiresUtc: 'x', resendAfterSeconds: 75 }, 75],
  ])('reads the resend wait of %j', (body, seconds) => {
    expect(resendAfterSecondsOf(body)).toBe(seconds);
  });

  it.each([null, {}, { resendAfterSeconds: '60' }, { resendAfterSeconds: -1 }, { resendAfterSeconds: 3601 }, { resendAfterSeconds: 1.5 }, { resendAfterSeconds: Number.NaN }])(
    'reads no resend wait from %j, so no countdown is invented',
    (body) => {
      expect(resendAfterSecondsOf(body)).toBeNull();
    },
  );

  it.each([
    null,
    'text',
    [],
    {},
    { signInId: '', codeDelivery: 'App', expiresUtc: 'x' },
    { signInId: 1, codeDelivery: 'App', expiresUtc: 'x' },
    { signInId: 's-1', expiresUtc: 'x' },
    { signInId: 's-1', codeDelivery: 'App' },
    { accountId: 'a-1', renewed: false, displayName: 'Telegram' },
  ])('does not take %j for a started sign-in', (body) => {
    expect(isTelegramSignInStarted(body)).toBe(false);
  });

  it.each([
    [{ signInId: 's-1', codeDelivery: 5, expiresUtc: null }, 's-1'],
    [{ signInId: 's-2' }, 's-2'],
    [{ signInId: 's-1', codeDelivery: 'App', expiresUtc: 'x' }, 's-1'],
  ])('reads the sign-in id of %j whatever else the body holds', (body, id) => {
    expect(telegramSignInIdOf(body)).toBe(id);
  });

  it.each([null, 'text', [], {}, { signInId: '' }, { signInId: 1 }, { signInId: null }, { accountId: 'a-1' }])(
    'reads no sign-in id from %j',
    (body) => {
      expect(telegramSignInIdOf(body)).toBeNull();
    },
  );

  it('recognises a completed sign-in', () => {
    expect(isTelegramSignInCompleted({ accountId: 'a-1', renewed: false, displayName: 'Telegram' })).toBe(true);
    expect(isTelegramSignInCompleted({ accountId: 'a-1', renewed: true, displayName: '' })).toBe(true);
  });

  it.each([
    null,
    {},
    { accountId: '', renewed: false, displayName: 'x' },
    { accountId: 'a-1', renewed: 'false', displayName: 'x' },
    { accountId: 'a-1', renewed: false },
    { signInId: 's-1', codeDelivery: 'App', expiresUtc: 'x' },
  ])('does not take %j for a completed sign-in', (body) => {
    expect(isTelegramSignInCompleted(body)).toBe(false);
  });

  it.each([
    'ApiCredentialsInvalid',
    'ApiIdPublished',
    'PhoneNumberInvalid',
    'PhoneNumberBanned',
    'NotRegistered',
    'CodeInvalid',
    'PasswordInvalid',
    'WrongAccount',
    'AccountAlreadyExists',
    'EmailLoginRequired',
    'TryMuchLater',
    'SessionMayRemain',
    'RenewalSuperseded',
    'TooManyWaiting',
    'NoFurtherDelivery',
  ])('reads the refusal kind %s', (kind) => {
    expect(telegramRefusalKindOf({ kind })).toBe(kind);
  });

  it.each([null, '', 'CodeInvalid', { kind: 'Other' }, { kind: 5 }, { kind: 13 }, { title: 'Bad Request', status: 400 }, { kind: 'toString' }, { kind: '__proto__' }])(
    'reads no refusal kind from %j',
    (body) => {
      expect(telegramRefusalKindOf(body)).toBeNull();
    },
  );
});
