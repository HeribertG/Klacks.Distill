// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { passwordRejectionText } from './password-rejection-text.helper';

describe('passwordRejectionText', () => {
  it('gives a rejected password at Hostpoint the short sentence and the Hostpoint hint as advice', () => {
    expect(passwordRejectionText('connection-test.kind.authentication-failed', 'imap.mail.hostpoint.ch')).toEqual({
      key: 'connection-test.kind.authentication-failed-provider',
      adviceKey: 'mail-provider.hint.hostpoint',
    });
    expect(passwordRejectionText('last-error.login-failed', 'IMAP.GMX.NET.')).toEqual({
      key: 'last-error.login-failed-provider',
      adviceKey: 'mail-provider.hint.gmx',
    });
    expect(passwordRejectionText('last-error.login-failed', 'imap.gmail.com').adviceKey).toBe('mail-provider.hint.google');
  });

  it('keeps the generic sentence about app passwords for a server without a hint', () => {
    for (const host of ['imap.example.org', 'imap.mail.hostpoint.ch.evil.example', null, undefined]) {
      expect(passwordRejectionText('connection-test.kind.authentication-failed', host)).toEqual({
        key: 'connection-test.kind.authentication-failed',
        adviceKey: null,
      });
    }
  });

  it('leaves every other text as it is', () => {
    expect(passwordRejectionText('connection-test.kind.server-unreachable', 'imap.mail.hostpoint.ch')).toEqual({
      key: 'connection-test.kind.server-unreachable',
      adviceKey: null,
    });
  });
});
