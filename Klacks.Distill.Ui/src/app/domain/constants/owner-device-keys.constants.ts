// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const OWNER_DEVICE_PLATFORM_KEYS: Readonly<Record<string, string>> = {
  IPhone: 'profile.devices.platform.iphone',
  IPad: 'profile.devices.platform.ipad',
  Android: 'profile.devices.platform.android',
  Windows: 'profile.devices.platform.windows',
  MacOs: 'profile.devices.platform.macos',
  Linux: 'profile.devices.platform.linux',
};

export const OWNER_DEVICE_PLATFORM_FALLBACK_KEY = 'profile.devices.platform.unknown';

export const OWNER_DEVICE_BROWSER_KEYS: Readonly<Record<string, string>> = {
  Safari: 'profile.devices.browser.safari',
  Chrome: 'profile.devices.browser.chrome',
  Edge: 'profile.devices.browser.edge',
  Firefox: 'profile.devices.browser.firefox',
};

export const OWNER_DEVICE_BROWSER_FALLBACK_KEY = 'profile.devices.browser.other';
