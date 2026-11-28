// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { endpointChanged, isAbsoluteHttpUrl, isAllowedNewProviderAddress, isThisComputer } from './provider-address.helper';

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

describe('isAllowedNewProviderAddress', () => {
  it('allows https and http to this computer', () => {
    expect(isAllowedNewProviderAddress('https://api.example.org/v1/')).toBe(true);
    expect(isAllowedNewProviderAddress(' http://localhost:11434/v1/ ')).toBe(true);
  });

  it('refuses http to another host, user info, a fragment and anything that is no address', () => {
    expect(isAllowedNewProviderAddress('http://api.example.org/')).toBe(false);
    expect(isAllowedNewProviderAddress('https://u:p@api.example.org/')).toBe(false);
    expect(isAllowedNewProviderAddress('https://api.example.org/#x')).toBe(false);
    expect(isAllowedNewProviderAddress('https://api.example.org/#')).toBe(false);
    expect(isAllowedNewProviderAddress('nope')).toBe(false);
  });
});
