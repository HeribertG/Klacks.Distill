// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { joinMishearings, splitMishearings } from './speech-glossary-mishearings.helper';

describe('splitMishearings', () => {
  it('splits at each comma, trims every part and drops empty parts', () => {
    expect(splitMishearings(' Klaxi , Klacksi,, ,Clacksy ')).toEqual(['Klaxi', 'Klacksi', 'Clacksy']);
  });

  it('gives an empty list for an empty or blank text', () => {
    expect(splitMishearings('')).toEqual([]);
    expect(splitMishearings(' , ')).toEqual([]);
  });

  it('keeps spaces inside a part', () => {
    expect(splitMishearings('Klack see, Distil')).toEqual(['Klack see', 'Distil']);
  });
});

describe('joinMishearings', () => {
  it('joins the list with a comma and a space', () => {
    expect(joinMishearings(['Klaxi', 'Klacksi'])).toBe('Klaxi, Klacksi');
    expect(joinMishearings([])).toBe('');
  });
});
