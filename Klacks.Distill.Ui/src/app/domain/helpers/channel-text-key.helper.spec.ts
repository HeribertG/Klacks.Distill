// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CHANNEL_SETUP_TEXT_FALLBACK_KEY } from '../constants/channel-setup.constants';
import { channelTextKey } from './channel-text-key.helper';

describe('channelTextKey', () => {
  it('keeps a key of the guide or of a kind name', () => {
    expect(channelTextKey('channel-setup.help.mail')).toBe('channel-setup.help.mail');
    expect(channelTextKey('account-kind.slack')).toBe('account-kind.slack');
  });

  it('keeps a key of the explanations the setup playbooks name', () => {
    expect(channelTextKey('connection-test.kind.failed')).toBe('connection-test.kind.failed');
    expect(channelTextKey('device-code.error.expired')).toBe('device-code.error.expired');
    expect(channelTextKey('linked-device.failure.expired')).toBe('linked-device.failure.expired');
    expect(channelTextKey('linked-device.error.helper-missing')).toBe('linked-device.error.helper-missing');
    expect(channelTextKey('last-error.other')).toBe('last-error.other');
  });

  it('turns any other value into the fallback key', () => {
    expect(channelTextKey('errors.generic')).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey('errors.unreachable')).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey('connection-test.title')).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey('device-code.title')).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey('linked-device.session.title')).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey('')).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey(undefined)).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey(null)).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
  });
});
