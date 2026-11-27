// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { describe, expect, it } from 'vitest';
import { SEARCH_MAX_LENGTH, SEARCH_MAX_WORDS } from '../constants/search.constants';
import { normalizeSearchText } from './search-text.helper';

describe('normalizeSearchText', () => {
  it('returns an empty text for an empty text and for spaces only', () => {
    expect(normalizeSearchText('')).toBe('');
    expect(normalizeSearchText('   ')).toBe('');
    expect(normalizeSearchText(' \t\n ')).toBe('');
  });

  it('trims the text and collapses every run of white space to one space', () => {
    expect(normalizeSearchText('  anna   meier  ')).toBe('anna meier');
  });

  it('treats tabs and line breaks between words as separators', () => {
    expect(normalizeSearchText('one\ttwo\nthree\r\nfour\t \n five')).toBe('one two three four five');
  });

  it('keeps exactly the allowed number of words unchanged', () => {
    expect(SEARCH_MAX_WORDS).toBe(5);
    expect(normalizeSearchText('one two three four five')).toBe('one two three four five');
  });

  it('keeps only the first words when there are more than allowed', () => {
    expect(normalizeSearchText('one two three four five six')).toBe('one two three four five');
    expect(normalizeSearchText(' one  two three four five six seven eight ')).toBe('one two three four five');
  });

  it('cuts a text longer than the limit to the limit and does not end on a space', () => {
    const long = 'a'.repeat(SEARCH_MAX_LENGTH + 40);
    expect(normalizeSearchText(long)).toBe('a'.repeat(SEARCH_MAX_LENGTH));

    const withSpaceAtTheCut = `${'a'.repeat(SEARCH_MAX_LENGTH - 1)} bbbb`;
    expect(normalizeSearchText(withSpaceAtTheCut)).toBe('a'.repeat(SEARCH_MAX_LENGTH - 1));
  });

  it('never leaves half of a surrogate pair at the cut, so the text can still be encoded', () => {
    const text = `${'a'.repeat(SEARCH_MAX_LENGTH - 1)}\u{1F600}`;
    const result = normalizeSearchText(text);

    expect(result).toBe('a'.repeat(SEARCH_MAX_LENGTH - 1));
    expect(() => encodeURIComponent(result)).not.toThrow();
  });
});
