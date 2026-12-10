// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechGlossaryErrorKeys } from '../constants/speech-glossary-error-keys.constants';
import { GENERIC_ERROR_KEY, UNREACHABLE_ERROR_KEY } from './error-key.helper';
import { speechGlossaryFailure } from './speech-glossary-failure.helper';

const problem = (...fields: string[]): unknown => ({ errors: Object.fromEntries(fields.map((field) => [field, ['The input was not valid.']])) });

describe('speechGlossaryFailure', () => {
  it('names the field Term of a 400', () => {
    expect(speechGlossaryFailure(400, problem('Term'))).toEqual({
      termErrorKey: SpeechGlossaryErrorKeys.TERM,
      mishearingsErrorKey: null,
      errorKey: null,
      sessionEnded: false,
    });
  });

  it('names the field Mishearings of a 400', () => {
    expect(speechGlossaryFailure(400, problem('Mishearings')).mishearingsErrorKey).toBe(SpeechGlossaryErrorKeys.MISHEARINGS);
    expect(speechGlossaryFailure(400, problem('Mishearings')).termErrorKey).toBeNull();
  });

  it('names both fields when the API names both', () => {
    const result = speechGlossaryFailure(400, problem('Term', 'Mishearings'));

    expect(result.termErrorKey).toBe(SpeechGlossaryErrorKeys.TERM);
    expect(result.mishearingsErrorKey).toBe(SpeechGlossaryErrorKeys.MISHEARINGS);
    expect(result.errorKey).toBeNull();
  });

  it('gives the generic text for a 400 without a known field', () => {
    expect(speechGlossaryFailure(400, problem('Other')).errorKey).toBe(GENERIC_ERROR_KEY);
    expect(speechGlossaryFailure(400, null).errorKey).toBe(GENERIC_ERROR_KEY);
  });

  it.each([
    [409, SpeechGlossaryErrorKeys.LIMIT],
    [404, SpeechGlossaryErrorKeys.NOT_FOUND],
    [0, UNREACHABLE_ERROR_KEY],
    [500, GENERIC_ERROR_KEY],
  ])('names the text of status %i', (status, key) => {
    expect(speechGlossaryFailure(status, null)).toEqual({ termErrorKey: null, mishearingsErrorKey: null, errorKey: key, sessionEnded: false });
  });

  it('reads the fields only for a 400', () => {
    expect(speechGlossaryFailure(409, problem('Term')).termErrorKey).toBeNull();
  });

  it('is silent for 401 and marks the session as ended', () => {
    expect(speechGlossaryFailure(401, null)).toEqual({ termErrorKey: null, mishearingsErrorKey: null, errorKey: null, sessionEnded: true });
  });
});
