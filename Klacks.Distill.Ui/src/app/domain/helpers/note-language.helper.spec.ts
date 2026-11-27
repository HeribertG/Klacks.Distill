// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { isValidNoteLanguage } from './note-language.helper';

describe('isValidNoteLanguage', () => {
  it.each(['de', 'en', 'fr', 'gsw', 'en-GB', 'zh-Hant-TW', 'de-CH'])('accepts %s', (code) => {
    expect(isValidNoteLanguage(code)).toBe(true);
  });

  it('accepts a code with spaces around it (it is trimmed before it is sent)', () => {
    expect(isValidNoteLanguage('  de ')).toBe(true);
  });

  it.each(['', 'd', 'deutsch', 'de_CH', 'de-', 'de-C', 'en-GB-x-abc-def', 'de CH', 'dé'])('refuses "%s"', (code) => {
    expect(isValidNoteLanguage(code)).toBe(false);
  });

  it('refuses a code with a line break', () => {
    expect(isValidNoteLanguage('de\nen')).toBe(false);
  });

  it('refuses a code above 10 characters although every part is fine', () => {
    expect(isValidNoteLanguage('zh-Hant-TWxyz')).toBe(false);
    expect(isValidNoteLanguage('en-abcdefgh')).toBe(false);
  });
});
