// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SecondFactorStatus } from '../models/session/second-factor-status.interface';
import { isPasskeyOnlyOwner } from './passkey-only-owner.helper';

const status = (totpEnabled: boolean, passkeyCount?: number): SecondFactorStatus => ({
  totpEnabled,
  totpEnrolledUtc: null,
  recoveryCodesLeft: 0,
  canDisable: false,
  replaceNeedsCurrentCode: false,
  passkeyCount,
});

describe('isPasskeyOnlyOwner', () => {
  it('is true only in the internet mode for an owner with a passkey and without the app', () => {
    expect(isPasskeyOnlyOwner(status(false, 1), true)).toBe(true);
    expect(isPasskeyOnlyOwner(status(true, 1), true)).toBe(false);
    expect(isPasskeyOnlyOwner(status(false, 0), true)).toBe(false);
    expect(isPasskeyOnlyOwner(status(false), true)).toBe(false);
    expect(isPasskeyOnlyOwner(status(false, 1), false)).toBe(false);
  });
});
