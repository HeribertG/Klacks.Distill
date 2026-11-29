// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechStatusKeys } from '../constants/speech-error-keys.constants';
import { SpeechStatus } from '../models/speech/speech-status.interface';
import { speechStatusTextKey } from './speech-status-text.helper';

const status = (overrides: Partial<SpeechStatus>): SpeechStatus => ({ engine: 'LocalStt', ready: false, reason: null, ...overrides });

describe('speechStatusTextKey', () => {
  it('is null while the state is not known', () => {
    expect(speechStatusTextKey(null)).toBeNull();
  });

  it('names ready, and the text of each reason', () => {
    expect(speechStatusTextKey(status({ ready: true }))).toBe(SpeechStatusKeys.READY);
    expect(speechStatusTextKey(status({ reason: 'NotConfigured' }))).toBe(SpeechStatusKeys.NOT_CONFIGURED);
    expect(speechStatusTextKey(status({ reason: 'Unreachable' }))).toBe(SpeechStatusKeys.UNREACHABLE);
    expect(speechStatusTextKey(status({ reason: 'Refused' }))).toBe(SpeechStatusKeys.REFUSED);
  });

  it('says "not set up" for a state that is neither ready nor has a reason', () => {
    expect(speechStatusTextKey(status({ engine: 'None' }))).toBe(SpeechStatusKeys.NOT_CONFIGURED);
  });
});
