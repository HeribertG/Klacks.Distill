// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OUTLOOK_WEB_HOSTS } from '../constants/open-link-hosts.constants';
import { MICROSOFT_SIGN_IN_HOSTS } from '../constants/microsoft-sign-in-hosts.constants';
import { safeHttpsUrl } from './safe-https-url.helper';

describe('safeHttpsUrl', () => {
  it('pins the list of Microsoft sign-in hosts: exact names, no wildcard, no leading dot', () => {
    expect([...MICROSOFT_SIGN_IN_HOSTS]).toEqual([
      'microsoft.com',
      'www.microsoft.com',
      'login.microsoft.com',
      'login.microsoftonline.com',
      'login.live.com',
    ]);
  });

  it.each([
    ['https://microsoft.com/devicelogin', 'https://microsoft.com/devicelogin'],
    ['https://www.microsoft.com/link', 'https://www.microsoft.com/link'],
    ['https://login.microsoft.com/device', 'https://login.microsoft.com/device'],
    ['https://login.microsoftonline.com/common/oauth2/deviceauth', 'https://login.microsoftonline.com/common/oauth2/deviceauth'],
    ['https://login.live.com/oauth20_remoteconnect.srf', 'https://login.live.com/oauth20_remoteconnect.srf'],
    ['https://MICROSOFT.com', 'https://microsoft.com/'],
    ['https://Login.Live.COM/x', 'https://login.live.com/x'],
  ])('accepts the Microsoft page %s', (value, expected) => {
    expect(safeHttpsUrl(value, MICROSOFT_SIGN_IN_HOSTS)).toBe(expected);
  });

  it.each(MICROSOFT_SIGN_IN_HOSTS)('accepts the listed host %s over https only', (host) => {
    expect(safeHttpsUrl(`https://${host}/x`, MICROSOFT_SIGN_IN_HOSTS)).toBe(`https://${host}/x`);
    expect(safeHttpsUrl(`http://${host}/x`, MICROSOFT_SIGN_IN_HOSTS)).toBeNull();
  });

  it.each([
    'http://microsoft.com/devicelogin',
    'javascript:alert(1)',
    'data:text/html,x',
    '/relative',
    '',
    'https://evil.microsoft.com/devicelogin',
    'https://a.b.microsoft.com/devicelogin',
    'https://account.microsoft.com/devicelogin',
    'https://sub.login.microsoftonline.com/x',
    'https://sub.login.live.com/x',
    'https://microsoftonline.com/x',
    'https://live.com/x',
    'https://evilmicrosoft.com/devicelogin',
    'https://microsoft.com.evil.example/devicelogin',
    'https://x@evil.example/devicelogin',
    'https://user:secret@microsoft.com/devicelogin',
    'https://microsoft.com@evil.example/devicelogin',
    'https://microsoft.com:8443/devicelogin',
    'https://microsoft.com:443@evil.example/',
    'https://login.live.com.example/',
    'https://microsoft.com./devicelogin',
    'https://login.live.com./x',
    'https://evil。microsoft.com/devicelogin',
    'https://evil．microsoft.com/devicelogin',
    'https://microsoft.com%2eevil.example/',
    'https://microsоft.com/devicelogin',
  ])('refuses %s', (value) => {
    expect(safeHttpsUrl(value, MICROSOFT_SIGN_IN_HOSTS)).toBeNull();
  });

  it('treats the default port as no port and refuses every other explicit port', () => {
    expect(safeHttpsUrl('https://microsoft.com:443/x', MICROSOFT_SIGN_IN_HOSTS)).toBe('https://microsoft.com/x');
    expect(safeHttpsUrl('https://microsoft.com:80/x', MICROSOFT_SIGN_IN_HOSTS)).toBeNull();
    expect(safeHttpsUrl('https://microsoft.com:444/x', MICROSOFT_SIGN_IN_HOSTS)).toBeNull();
  });

  describe('host tricks against the Outlook hosts', () => {
    it.each([
      'https://outlook.live.com@evil.com/owa/?x=1',
      'https://outlook.live.com:secret@evil.com/owa/?x=1',
      'https://outlook.live.com./owa/?x=1',
      'https://outlook.live.com.evil.com/owa/?x=1',
      'https://evil.com/outlook.live.com/owa/?x=1',
      'https://evil.com/?h=outlook.live.com',
      'https://outlook.live.com%2eevil.com/owa/?x=1',
      'https://outlook。live。com。evil.com/owa/?x=1',
    ])('refuses %s', (value) => {
      expect(safeHttpsUrl(value, OUTLOOK_WEB_HOSTS)).toBeNull();
    });

    it('takes a backslash for a slash like the browser does, so the host that is kept is the real one', () => {
      expect(safeHttpsUrl('https://outlook.live.com\\@evil.com/owa/?x=1', OUTLOOK_WEB_HOSTS)).toBe('https://outlook.live.com/@evil.com/owa/?x=1');
    });
  });
});
