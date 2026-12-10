// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The card a move between note cards lands on. Left and right go one card back or on in reading order, Home and End to the first
 * and the last card; up and down go to the row above or below in the responsive grid, to the card whose middle is closest to the
 * middle of the current one. The rows come from the boxes of the cards; when there is no layout (no card has a size), up and
 * down fall back to one card back or on. A move past the first or the last card stays where it is.
 * @param boxes - The boxes of the cards in list order
 * @param index - The index of the current card
 * @param move - The move
 */
import { CardBox } from './card-box.interface';
import { NoteNavigation } from './note-navigation.type';

const ROW_TOLERANCE_PX = 2;
const BACK = -1;
const ON = 1;
const HALVES = 2;

const clamp = (index: number, count: number): number => Math.min(Math.max(index, 0), count - 1);
const middleOf = (box: CardBox): number => box.left + box.width / HALVES;
const hasLayout = (boxes: readonly CardBox[]): boolean => boxes.some((box) => box.width > 0 || box.height > 0);

export function cardIndexAfter(boxes: readonly CardBox[], index: number, move: NoteNavigation): number {
  const count = boxes.length;
  if (count === 0) return index;
  switch (move) {
    case 'first':
      return 0;
    case 'last':
      return count - 1;
    case 'previous':
      return clamp(index + BACK, count);
    case 'next':
      return clamp(index + ON, count);
    case 'up':
      return hasLayout(boxes) ? rowStep(boxes, index, BACK) : clamp(index + BACK, count);
    case 'down':
      return hasLayout(boxes) ? rowStep(boxes, index, ON) : clamp(index + ON, count);
  }
}

function rowStep(boxes: readonly CardBox[], index: number, direction: number): number {
  const current = boxes[index];
  const tops = boxes.map((box) => box.top).filter((top) => (top - current.top) * direction > ROW_TOLERANCE_PX);
  if (tops.length === 0) return index;
  const rowTop = direction > 0 ? Math.min(...tops) : Math.max(...tops);
  const middle = middleOf(current);
  let best = index;
  let bestDistance = Number.POSITIVE_INFINITY;
  boxes.forEach((box, candidate) => {
    const distance = Math.abs(middleOf(box) - middle);
    if (Math.abs(box.top - rowTop) <= ROW_TOLERANCE_PX && distance < bestDistance) {
      best = candidate;
      bestDistance = distance;
    }
  });
  return best;
}
