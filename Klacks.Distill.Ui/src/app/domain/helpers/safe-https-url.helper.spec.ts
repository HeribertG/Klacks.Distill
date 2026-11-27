// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MICROSOFT_SIGN_IN_DOMAINS } from '../constants/microsoft-sign-in-hosts.constants';
import { safeHttpsUrl } from './safe-https-url.helper';

describe('safeHttpsUrl', () => {
  it.each([
    ['https://microsoft.com/devicelogin', 'https://microsoft.com/devicelogin'],
    ['https://www.microsoft.com/link', 'https://www.microsoft.com/link'],
    ['https://login.microsoftonline.com/common/oauth2/deviceauth', 'https://login.microsoftonline.com/common/oauth2/deviceauth'],
    ['https://login.live.com/oauth20_remoteconnect.srf', 'https://login.live.com/oauth20_remoteconnect.srf'],
    ['https://MICROSOFT.com', 'https://microsoft.com/'],
  ])('accepts the Microsoft page %s', (value, expected) => {
    expect(safeHttpsUrl(value, MICROSOFT_SIGN_IN_DOMAINS)).toBe(expected);
  });

  it.each([
    'http://microsoft.com/devicelogin',
    'javascript:alert(1)',
    'data:text/html,x',
    '/relative',
    '',
    'https://evilmicrosoft.com/devicelogin',
    'https://microsoft.com.evil.example/devicelogin',
    'https://x@evil.example/devicelogin',
    'https://user:secret@microsoft.com/devicelogin',
    'https://microsoft.com:8443/devicelogin',
    'https://login.live.com.example/',
  ])('refuses %s', (value) => {
    expect(safeHttpsUrl(value, MICROSOFT_SIGN_IN_DOMAINS)).toBeNull();
  });
});
