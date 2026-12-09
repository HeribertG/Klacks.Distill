// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isSettingsUrl } from './settings-url.helper';

describe('isSettingsUrl', () => {
  it('is true for the settings page with or without a fragment or query', () => {
    expect(isSettingsUrl('/settings')).toBe(true);
    expect(isSettingsUrl('/settings#ai')).toBe(true);
    expect(isSettingsUrl('/settings?open=1')).toBe(true);
    expect(isSettingsUrl('/settings/')).toBe(true);
  });

  it('is false for any other page', () => {
    expect(isSettingsUrl('/')).toBe(false);
    expect(isSettingsUrl('/notes')).toBe(false);
    expect(isSettingsUrl('/settingsx')).toBe(false);
    expect(isSettingsUrl('/profile#settings')).toBe(false);
    expect(isSettingsUrl('')).toBe(false);
  });
});
