// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { fromBase64, toBase64 } from '../../src/crypto/base64.js';

const MAX_LENGTH = 64;
const LARGE_LENGTH = 100_000;

describe('base64', () => {
  it('writes standard Base64 with padding, as the server does for byte arrays', () => {
    expect(toBase64(new Uint8Array([]))).toBe('');
    expect(toBase64(new Uint8Array([0]))).toBe('AA==');
    expect(toBase64(new Uint8Array([0xfb, 0xff]))).toBe('+/8=');
    expect(toBase64(new Uint8Array(16))).toBe('AAAAAAAAAAAAAAAAAAAAAA==');
  });

  it('round-trips every length from 0 to 64 bytes', () => {
    for (let length = 0; length <= MAX_LENGTH; length += 1) {
      const bytes = crypto.getRandomValues(new Uint8Array(length));
      const text = toBase64(bytes);
      expect(text).toBe(Buffer.from(bytes).toString('base64'));
      expect([...fromBase64(text)]).toEqual([...bytes]);
    }
  });

  it('round-trips a large value without overflowing the call stack', () => {
    const bytes = new Uint8Array(LARGE_LENGTH).fill(0xa5);
    expect(fromBase64(toBase64(bytes)).length).toBe(LARGE_LENGTH);
  });

  it.each(['-_8=', '+/8', 'AA=', 'A===', '====', 'AA=A', 'A', 'AAAAA', 'AA==AA==', ' AA==', 'AA==\n', 'AÄ=='])(
    'rejects %j',
    (text) => {
      expect(() => fromBase64(text)).toThrowError(new TypeError('base64-invalid'));
    },
  );
});
