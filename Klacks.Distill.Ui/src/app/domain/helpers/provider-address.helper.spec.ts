// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  endpointChanged,
  isAbsoluteHttpUrl,
  isAllowedProviderAddress,
  isOtherComputerAddress,
  isThisComputer,
  storedAddressLength,
} from './provider-address.helper';

describe('endpointChanged', () => {
  const stored = 'https://api.deepseek.com/v1/';

  it('is false for an empty or blank address (the stored one stays)', () => {
    expect(endpointChanged(stored, '')).toBe(false);
    expect(endpointChanged(stored, '   ')).toBe(false);
  });

  it('is false when only the path, the case of the host or an explicit default port differs', () => {
    expect(endpointChanged(stored, 'https://api.deepseek.com/v2/')).toBe(false);
    expect(endpointChanged(stored, 'HTTPS://API.DeepSeek.com/v1/')).toBe(false);
    expect(endpointChanged(stored, 'https://api.deepseek.com:443/v1/')).toBe(false);
    expect(endpointChanged(stored, '  https://api.deepseek.com/v1/  ')).toBe(false);
  });

  it('is true for another host, another port or another scheme', () => {
    expect(endpointChanged(stored, 'https://proxy.example.org/v1/')).toBe(true);
    expect(endpointChanged(stored, 'https://api.deepseek.com:8443/v1/')).toBe(true);
    expect(endpointChanged('http://localhost:11434/v1/', 'https://localhost:11434/v1/')).toBe(true);
  });

  it('is true when no address is stored and one is typed', () => {
    expect(endpointChanged(null, 'https://api.deepseek.com/v1/')).toBe(true);
  });

  it('is false for text that is no address at all (the server refuses it and changes nothing)', () => {
    expect(endpointChanged(stored, 'not an address')).toBe(false);
  });
});

describe('isAbsoluteHttpUrl', () => {
  it('accepts http and https addresses', () => {
    expect(isAbsoluteHttpUrl('https://api.example.org/v1/')).toBe(true);
    expect(isAbsoluteHttpUrl(' http://localhost:11434/v1/ ')).toBe(true);
  });

  it('refuses other schemes, relative text and empty text', () => {
    expect(isAbsoluteHttpUrl('ftp://example.org')).toBe(false);
    expect(isAbsoluteHttpUrl('javascript:alert(1)')).toBe(false);
    expect(isAbsoluteHttpUrl('api.example.org/v1')).toBe(false);
    expect(isAbsoluteHttpUrl('')).toBe(false);
  });
});

describe('isThisComputer', () => {
  it('is true for localhost, the 127 range and the IPv6 loopback, in any case', () => {
    expect(isThisComputer('localhost')).toBe(true);
    expect(isThisComputer('LocalHost')).toBe(true);
    expect(isThisComputer('127.0.0.1')).toBe(true);
    expect(isThisComputer('127.1.2.3')).toBe(true);
    expect(isThisComputer('[::1]')).toBe(true);
  });

  it('is false for other hosts', () => {
    expect(isThisComputer('api.example.org')).toBe(false);
    expect(isThisComputer('192.168.0.5')).toBe(false);
    expect(isThisComputer('localhost.example.org')).toBe(false);
  });
});

describe('isOtherComputerAddress', () => {
  it('is true for an address on another host', () => {
    expect(isOtherComputerAddress('https://stt.example.org/')).toBe(true);
    expect(isOtherComputerAddress('http://192.168.0.5:5095/')).toBe(true);
  });

  it('is false for this computer, an empty text and a text that is no address', () => {
    expect(isOtherComputerAddress('http://127.0.0.1:5095/')).toBe(false);
    expect(isOtherComputerAddress('http://localhost:5095/')).toBe(false);
    expect(isOtherComputerAddress('http://[::1]:5095/')).toBe(false);
    expect(isOtherComputerAddress('')).toBe(false);
    expect(isOtherComputerAddress('not an address')).toBe(false);
    expect(isOtherComputerAddress('localhost:5095')).toBe(false);
  });
});

describe('isAllowedProviderAddress', () => {
  it('allows https with and without a key', () => {
    expect(isAllowedProviderAddress('https://api.example.org/v1/', true)).toBe(true);
    expect(isAllowedProviderAddress('https://api.example.org/v1/', false)).toBe(true);
  });

  it('allows http to this computer with and without a key', () => {
    expect(isAllowedProviderAddress(' http://localhost:11434/v1/ ', true)).toBe(true);
    expect(isAllowedProviderAddress('http://127.0.0.1:11434/', true)).toBe(true);
    expect(isAllowedProviderAddress('http://[::1]:11434/', true)).toBe(true);
    expect(isAllowedProviderAddress('http://localhost:11434/v1/', false)).toBe(true);
  });

  it('allows http to another computer only while the provider needs no key', () => {
    expect(isAllowedProviderAddress('http://192.168.0.5:11434/v1/', false)).toBe(true);
    expect(isAllowedProviderAddress('http://192.168.0.5:11434/v1/', true)).toBe(false);
    expect(isAllowedProviderAddress('http://api.example.org/', true)).toBe(false);
  });

  it('refuses user info, a query, a fragment and anything that is no address, with or without a key', () => {
    for (const requiresApiKey of [true, false]) {
      expect(isAllowedProviderAddress('https://u:p@api.example.org/', requiresApiKey)).toBe(false);
      expect(isAllowedProviderAddress('https://u@api.example.org/', requiresApiKey)).toBe(false);
      expect(isAllowedProviderAddress('https://@api.example.org/', requiresApiKey)).toBe(false);
      expect(isAllowedProviderAddress('https://api.example.org/#x', requiresApiKey)).toBe(false);
      expect(isAllowedProviderAddress('https://api.example.org/#', requiresApiKey)).toBe(false);
      expect(isAllowedProviderAddress('https://api.example.org/v1?key=1', requiresApiKey)).toBe(false);
      expect(isAllowedProviderAddress('https://api.example.org/v1?', requiresApiKey)).toBe(false);
      expect(isAllowedProviderAddress('ftp://api.example.org/', requiresApiKey)).toBe(false);
      expect(isAllowedProviderAddress('nope', requiresApiKey)).toBe(false);
    }
  });

  it('does not take an at sign in the path for user info', () => {
    expect(isAllowedProviderAddress('https://api.example.org/v1/@team/', true)).toBe(true);
  });
});

describe('storedAddressLength', () => {
  it('counts the trailing slash the server appends', () => {
    expect(storedAddressLength('https://a.example.org')).toBe('https://a.example.org/'.length);
    expect(storedAddressLength('https://a.example.org/')).toBe('https://a.example.org/'.length);
    expect(storedAddressLength('  https://a.example.org  ')).toBe('https://a.example.org/'.length);
  });
});
