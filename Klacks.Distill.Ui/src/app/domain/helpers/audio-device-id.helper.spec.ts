// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { toAudioDeviceId } from './audio-device-id.helper';

describe('toAudioDeviceId', () => {
  it.each(['3f2a9c', 'abc+/=DEF', '{0.0.1.00000000}.{1234-5678}'])('accepts the printable id %j', (value) => {
    expect(toAudioDeviceId(value)).toBe(value);
  });

  it.each([null, '', ' ', 'two words', 'tab\there', 'new\nline', 'umlaut-ä', 'x'.repeat(513)])('refuses %j', (value) => {
    expect(toAudioDeviceId(value)).toBeNull();
  });

  it('accepts the longest id', () => {
    expect(toAudioDeviceId('x'.repeat(512))).not.toBeNull();
  });
});
