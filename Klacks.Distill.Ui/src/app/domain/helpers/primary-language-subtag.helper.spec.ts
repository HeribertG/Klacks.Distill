// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { primaryLanguageSubtag } from './primary-language-subtag.helper';

describe('primaryLanguageSubtag', () => {
  it.each([
    ['de', 'de'],
    ['en-GB', 'en'],
    ['EN-gb', 'en'],
    ['zh-Hant-TW', 'zh'],
    ['', ''],
  ])('turns "%s" into "%s"', (tag, expected) => {
    expect(primaryLanguageSubtag(tag)).toBe(expected);
  });
});
