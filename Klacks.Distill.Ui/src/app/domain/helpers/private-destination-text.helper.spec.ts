// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { INVALID_PORT, isPortText, noteOfText, portOfText, privateDestinationLabel } from './private-destination-text.helper';

describe('privateDestinationLabel', () => {
  it.each([
    ['192.168.1.20', null, '192.168.1.20'],
    ['192.168.1.0/24', null, '192.168.1.0/24'],
    ['::1', null, '::1'],
    ['192.168.1.20', 993, '192.168.1.20:993'],
    ['10.0.0.0/8', 11434, '10.0.0.0/8:11434'],
    ['::1', 11434, '[::1]:11434'],
    ['fd00::/8', 993, '[fd00::/8]:993'],
  ])('reads %s with the port %s as %s', (network, port, label) => {
    expect(privateDestinationLabel(network, port)).toBe(label);
  });
});

describe('isPortText', () => {
  it.each(['', '   ', '1', '993', ' 993 ', '65535'])('accepts "%s"', (text) => {
    expect(isPortText(text)).toBe(true);
  });

  it.each(['0', '65536', '70000', '-1', '9.5', '1e3', 'abc', '99 3', '123456', '993-', '99e'])('refuses "%s"', (text) => {
    expect(isPortText(text)).toBe(false);
  });
});

describe('portOfText', () => {
  it('gives no port for an empty text', () => {
    expect(portOfText('')).toBeNull();
    expect(portOfText('  ')).toBeNull();
  });

  it('gives the number of a port text', () => {
    expect(portOfText('993')).toBe(993);
    expect(portOfText(' 11434 ')).toBe(11434);
  });

  it.each(['70000', '65536', '0', 'abc', '993-', '99e', '-1', '9.5'])('marks "%s" as invalid, never as no port', (text) => {
    expect(portOfText(text)).toBe(INVALID_PORT);
  });
});

describe('noteOfText', () => {
  it('gives the trimmed note, and null for an empty one', () => {
    expect(noteOfText('  Office mail server ')).toBe('Office mail server');
    expect(noteOfText('')).toBeNull();
    expect(noteOfText('   ')).toBeNull();
  });
});
