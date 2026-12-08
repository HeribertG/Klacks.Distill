// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { VaultErrorKeys } from '../constants/vault-error-keys.constants';
import { vaultErrorKey } from './vault-error-key.helper';

describe('vaultErrorKey', () => {
  it('gives no text for a 401: the session interceptor opens the sign-in page', () => {
    expect(vaultErrorKey(401)).toBeNull();
  });

  it.each([
    [400, VaultErrorKeys.INVALID],
    [404, VaultErrorKeys.NOT_FOUND],
  ])('maps %i to %s', (status, key) => {
    expect(vaultErrorKey(status)).toBe(key);
  });

  it('gives the unreachable text for status 0, the empty key for a request the recovery way answered, and the generic text for anything else', () => {
    expect(vaultErrorKey(0)).toBe('errors.unreachable');
    expect(vaultErrorKey(-1)).toBe('');
    expect(vaultErrorKey(403)).toBe('errors.generic');
    expect(vaultErrorKey(409)).toBe('errors.generic');
    expect(vaultErrorKey(500)).toBe('errors.generic');
  });
});
