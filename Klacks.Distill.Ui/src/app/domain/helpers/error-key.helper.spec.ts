// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../constants/http-status.constants';
import { errorKeyFor, RECOVERY_WAY_HANDLED_KEY } from './error-key.helper';

describe('errorKeyFor', () => {
  const keys = { 409: 'setup.error.exists' };

  it('uses the documented key of the status', () => {
    expect(errorKeyFor(409, keys)).toBe('setup.error.exists');
  });

  it('says "not reachable" for status 0', () => {
    expect(errorKeyFor(0, keys)).toBe('errors.unreachable');
  });

  it('falls back to the generic text for an undocumented status', () => {
    expect(errorKeyFor(500, keys)).toBe('errors.generic');
    expect(errorKeyFor(403, keys)).toBe('errors.generic');
    expect(errorKeyFor(413, keys)).toBe('errors.generic');
  });

  it('gives the empty key, never null, for a request the recovery-way interceptor already answered', () => {
    const key = errorKeyFor(HttpStatus.HANDLED_ON_RECOVERY_WAY, { ...keys, 403: 'some.forbidden' });

    expect(key).toBe(RECOVERY_WAY_HANDLED_KEY);
    expect(key).toBe('');
    expect(key).not.toBeNull();
  });
});
