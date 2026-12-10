// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CardBox } from './card-box.interface';
import { cardIndexAfter } from './card-grid-step.helper';
import { NoteNavigation } from './note-navigation.type';

const box = (left: number, top: number, width = 300, height = 200): CardBox => ({ left, top, width, height });
const GRID_OF_FIVE: readonly CardBox[] = [box(0, 0), box(320, 0), box(640, 0), box(0, 220), box(320, 220)];
const NO_LAYOUT: readonly CardBox[] = [box(0, 0, 0, 0), box(0, 0, 0, 0), box(0, 0, 0, 0)];

describe('cardIndexAfter', () => {
  it.each<[number, NoteNavigation, number]>([
    [1, 'previous', 0],
    [0, 'previous', 0],
    [3, 'next', 4],
    [4, 'next', 4],
    [2, 'first', 0],
    [0, 'last', 4],
    [1, 'down', 4],
    [0, 'down', 3],
    [2, 'down', 4],
    [4, 'up', 1],
    [3, 'up', 0],
    [0, 'up', 0],
    [4, 'down', 4],
  ])('in a grid of three columns goes from card %i on %s to card %i', (index, move, expected) => {
    expect(cardIndexAfter(GRID_OF_FIVE, index, move)).toBe(expected);
  });

  it('goes one card back or on for up and down when the cards have no layout', () => {
    expect(cardIndexAfter(NO_LAYOUT, 1, 'down')).toBe(2);
    expect(cardIndexAfter(NO_LAYOUT, 1, 'up')).toBe(0);
    expect(cardIndexAfter(NO_LAYOUT, 2, 'down')).toBe(2);
  });

  it('keeps the index of an empty list', () => {
    expect(cardIndexAfter([], 0, 'next')).toBe(0);
  });
});
