// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { speechModelInstallKey } from './speech-model-install-key.helper';

describe('speechModelInstallKey', () => {
  it.each([
    ['ModelsInstalling', 'speech.models.installing'],
    ['ModelsInstallRetrying', 'speech.models.retrying'],
    ['VoiceNotInstalled', null],
    ['Refused', null],
    ['constructor', null],
    [null, null],
    [undefined, null],
  ])('maps %s to %s', (kind, key) => {
    expect(speechModelInstallKey(kind)).toBe(key);
  });
});
