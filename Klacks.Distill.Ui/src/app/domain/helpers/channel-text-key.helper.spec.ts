// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CHANNEL_SETUP_TEXT_FALLBACK_KEY } from '../constants/channel-setup.constants';
import { channelTextKey } from './channel-text-key.helper';

describe('channelTextKey', () => {
  it('keeps a key of the guide or of a kind name', () => {
    expect(channelTextKey('channel-setup.help.mail')).toBe('channel-setup.help.mail');
    expect(channelTextKey('account-kind.slack')).toBe('account-kind.slack');
  });

  it('turns any other value into the fallback key', () => {
    expect(channelTextKey('errors.generic')).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey('')).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey(undefined)).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
    expect(channelTextKey(null)).toBe(CHANNEL_SETUP_TEXT_FALLBACK_KEY);
  });
});
