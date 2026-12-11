// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PendingSecurityChange } from '../models/session/pending-security-change.interface';
import { pendingChangeDetailKey, pendingChangeKindKey } from './pending-change-keys.helper';

const CHANGE: PendingSecurityChange = {
  kind: 'PasswordChange',
  passkeyId: null,
  requestedUtc: '2026-12-06T08:00:00Z',
  effectiveUtc: '2026-12-08T08:00:00Z',
};

describe('pending change keys', () => {
  it('names a waiting change by its sign-in log kind and the time from when it may be done', () => {
    expect(pendingChangeKindKey(CHANGE)).toBe('profile.sign-ins.kind.password-change');
    expect(pendingChangeDetailKey(CHANGE)).toBe('profile.pending-changes.effective');
  });

  it("names a passkey added on the recovery way by the time from when it counts as the owner's", () => {
    expect(pendingChangeDetailKey({ ...CHANGE, kind: 'PasskeyAdded' })).toBe('profile.pending-changes.trusted-from');
  });

  it('falls back to the general name for a kind it does not know', () => {
    expect(pendingChangeKindKey({ ...CHANGE, kind: 'Unknown' })).toBe('profile.sign-ins.kind.unknown');
  });
});
