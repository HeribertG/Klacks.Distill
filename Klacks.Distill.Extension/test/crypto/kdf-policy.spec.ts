// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { assertKdfAllowed } from '../../src/crypto/kdf-policy.js';
import type { KdfParameters } from '../../src/crypto/kdf-parameters.interface.js';
import { VaultCryptoError } from '../../src/crypto/vault-crypto-error.js';

const ALGORITHM = 'PBKDF2-SHA256';
const salt = new Uint8Array(16);

function codeOf(kdf: KdfParameters): string | undefined {
  try {
    assertKdfAllowed(kdf);
  } catch (error) {
    return error instanceof VaultCryptoError ? error.code : 'other';
  }
  return undefined;
}

describe('kdf policy', () => {
  it('accepts the floor and the ceiling', () => {
    expect(codeOf({ algorithm: ALGORITHM, iterations: 600_000, salt })).toBeUndefined();
    expect(codeOf({ algorithm: ALGORITHM, iterations: 1_000_000, salt })).toBeUndefined();
    expect(codeOf({ algorithm: ALGORITHM, iterations: 10_000_000, salt })).toBeUndefined();
  });

  it.each([599_999, 10_000_001, 0, -1, 1.5, 600_000.5, Number.NaN, Number.POSITIVE_INFINITY])('refuses %d iterations', (iterations) => {
    expect(codeOf({ algorithm: ALGORITHM, iterations, salt })).toBe('kdf-rejected');
  });

  it('refuses iterations that are not a number', () => {
    expect(codeOf({ algorithm: ALGORITHM, iterations: '600000' as unknown as number, salt })).toBe('kdf-rejected');
  });

  it.each(['PBKDF2-SHA1', 'pbkdf2-sha256', 'PBKDF2-SHA512', ''])('refuses the algorithm %j', (algorithm) => {
    expect(codeOf({ algorithm, iterations: 600_000, salt })).toBe('kdf-rejected');
  });

  it('refuses a salt of another length or kind', () => {
    expect(codeOf({ algorithm: ALGORITHM, iterations: 600_000, salt: new Uint8Array(15) })).toBe('kdf-rejected');
    expect(codeOf({ algorithm: ALGORITHM, iterations: 600_000, salt: new Uint8Array(17) })).toBe('kdf-rejected');
    const plainArray = Array.from({ length: 16 }, () => 0) as unknown as Uint8Array;
    expect(codeOf({ algorithm: ALGORITHM, iterations: 600_000, salt: plainArray })).toBe('kdf-rejected');
  });
});
