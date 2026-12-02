// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechSaveErrorKeys } from '../constants/speech-error-keys.constants';
import { GENERIC_ERROR_KEY, UNREACHABLE_ERROR_KEY } from './error-key.helper';
import { speechSaveErrorKey } from './speech-save-error-key.helper';

const problem = (field: string): unknown => ({ errors: { [field]: ['The input was not valid.'] } });

describe('speechSaveErrorKey', () => {
  it.each([
    ['Engine', SpeechSaveErrorKeys.ENGINE],
    ['$.engine', SpeechSaveErrorKeys.ENGINE],
    ['ReplyVoice', SpeechSaveErrorKeys.VOICE],
  ])('tells a 400 with the field %s apart', (field, key) => {
    expect(speechSaveErrorKey(400, problem(field))).toBe(key);
  });

  it('uses the general text for a 400 without a field it knows, also for the old address and key fields', () => {
    expect(speechSaveErrorKey(400, problem('Other'))).toBe(SpeechSaveErrorKeys.INVALID);
    expect(speechSaveErrorKey(400, problem('LocalSttUrl'))).toBe(SpeechSaveErrorKeys.INVALID);
    expect(speechSaveErrorKey(400, problem('ApiKey'))).toBe(SpeechSaveErrorKeys.INVALID);
    expect(speechSaveErrorKey(400, null)).toBe(SpeechSaveErrorKeys.INVALID);
  });

  it('names the too-large text for 413, the unreachable text for 0 and the generic text otherwise', () => {
    expect(speechSaveErrorKey(413, null)).toBe(SpeechSaveErrorKeys.TOO_LARGE);
    expect(speechSaveErrorKey(0, null)).toBe(UNREACHABLE_ERROR_KEY);
    expect(speechSaveErrorKey(500, null)).toBe(GENERIC_ERROR_KEY);
    expect(speechSaveErrorKey(415, null)).toBe(GENERIC_ERROR_KEY);
  });

  it('is silent for 401', () => {
    expect(speechSaveErrorKey(401, null)).toBeNull();
  });

  it('reads the field of a 400 only when the status is 400', () => {
    expect(speechSaveErrorKey(500, problem('Engine'))).toBe(GENERIC_ERROR_KEY);
  });
});
