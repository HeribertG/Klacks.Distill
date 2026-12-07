// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { isGuid } from '../../src/shared/guid.js';
import { VAULT_SERVICE_KEYS } from '../../src/shared/vault-service-keys.js';

describe('vault service keys', () => {
  it('lists the twelve mail services and the five chat kinds with a password login', () => {
    expect(VAULT_SERVICE_KEYS.length).toBe(17);
    expect(new Set(VAULT_SERVICE_KEYS).size).toBe(17);
    for (const key of VAULT_SERVICE_KEYS) expect(key).toMatch(/^[a-z]+$/);
    expect(VAULT_SERVICE_KEYS).toContain('instagram');
    expect(VAULT_SERVICE_KEYS).toContain('hackernews');
    for (const absent of ['telegram', 'whatsapp', 'signal', 'imap']) expect(VAULT_SERVICE_KEYS).not.toContain(absent);
  });
});

describe('isGuid', () => {
  it('accepts only the 36-character form with dashes', () => {
    expect(isGuid('0f8fad5b-d9cb-469f-a165-70867728950e')).toBe(true);
    expect(isGuid('0F8FAD5B-D9CB-469F-A165-70867728950E')).toBe(true);
    for (const other of ['', '0f8fad5bd9cb469fa16570867728950e', '0f8fad5b-d9cb-469f-a165-70867728950e0', '../x', '{0f8fad5b-d9cb-469f-a165-70867728950e}', 5, null, undefined]) {
      expect(isGuid(other)).toBe(false);
    }
  });
});
