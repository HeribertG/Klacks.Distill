// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechErrorKeys, SpeechModelKeys } from '../constants/speech-error-keys.constants';
import { GENERIC_ERROR_KEY, UNREACHABLE_ERROR_KEY } from './error-key.helper';
import { speechFailureKindOf } from './speech-failure-kind.helper';
import { speechTranscribeErrorKey } from './speech-transcribe-error-key.helper';

describe('speechTranscribeErrorKey', () => {
  it('names the text of every documented answer', () => {
    expect(speechTranscribeErrorKey(409, { kind: 'NotConfigured' })).toBe(SpeechErrorKeys.NOT_CONFIGURED);
    expect(speechTranscribeErrorKey(429, { kind: 'Busy' })).toBe(SpeechErrorKeys.BUSY);
    expect(speechTranscribeErrorKey(502, { kind: 'Unreachable' })).toBe(SpeechErrorKeys.UNREACHABLE);
    expect(speechTranscribeErrorKey(502, { kind: 'Refused' })).toBe(SpeechErrorKeys.REFUSED);
    expect(speechTranscribeErrorKey(502, { kind: 'BadAnswer' })).toBe(SpeechErrorKeys.BAD_ANSWER);
    expect(speechTranscribeErrorKey(413, null)).toBe(SpeechErrorKeys.TOO_LARGE);
    expect(speechTranscribeErrorKey(415, null)).toBe(SpeechErrorKeys.REJECTED);
    expect(speechTranscribeErrorKey(400, null)).toBe(SpeechErrorKeys.REJECTED);
  });

  it('gives the calm hint for a 409 while the speech models are installed or tried again, and "not set up" otherwise', () => {
    expect(speechTranscribeErrorKey(409, { kind: 'ModelsInstalling' })).toBe(SpeechModelKeys.INSTALLING);
    expect(speechTranscribeErrorKey(409, { kind: 'ModelsInstallRetrying' })).toBe(SpeechModelKeys.RETRYING);
    expect(speechTranscribeErrorKey(409, null)).toBe(SpeechErrorKeys.NOT_CONFIGURED);
    expect(speechTranscribeErrorKey(409, { kind: 'Surprise' })).toBe(SpeechErrorKeys.NOT_CONFIGURED);
  });

  it('says "Distill does not answer" for status 0', () => {
    expect(speechTranscribeErrorKey(0, null)).toBe(UNREACHABLE_ERROR_KEY);
  });

  it('is silent for 401, because the session interceptor reacts', () => {
    expect(speechTranscribeErrorKey(401, null)).toBeNull();
  });

  it.each([500, 503, 404, 403])('uses the generic text for status %i', (status) => {
    expect(speechTranscribeErrorKey(status, null)).toBe(GENERIC_ERROR_KEY);
  });

  it('uses the generic text for a 502 without a known kind', () => {
    expect(speechTranscribeErrorKey(502, null)).toBe(GENERIC_ERROR_KEY);
    expect(speechTranscribeErrorKey(502, { kind: 'Other' })).toBe(GENERIC_ERROR_KEY);
    expect(speechTranscribeErrorKey(502, 'text')).toBe(GENERIC_ERROR_KEY);
  });
});

describe('speechFailureKindOf', () => {
  it('reads only a text kind', () => {
    expect(speechFailureKindOf({ kind: 'Busy' })).toBe('Busy');
    expect(speechFailureKindOf({ kind: 3 })).toBeNull();
    expect(speechFailureKindOf({})).toBeNull();
    expect(speechFailureKindOf(null)).toBeNull();
    expect(speechFailureKindOf('Busy')).toBeNull();
  });
});
