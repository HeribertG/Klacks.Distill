// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AssistantBarPosition } from '../constants/assistant-bar-position.constants';
import { AssistantBarRect } from '../models/assistant/assistant-bar-rect.interface';
import { BAR_HOME, clampBarOffset, isBarHome, moveOfKey, offsetOf, offsetValue, overlayPlacementOf, shiftBarRect } from './assistant-bar-position.helper';

const BOUNDS: AssistantBarRect = { left: 100, top: 65, right: 1000, bottom: 776 };
const BASE: AssistantBarRect = { left: 200, top: 700, right: 900, bottom: 760 };

describe('clampBarOffset', () => {
  it('keeps an offset that fits', () => {
    expect(clampBarOffset({ x: -50, y: -300 }, BASE, BOUNDS)).toEqual({ x: -50, y: -300 });
    expect(clampBarOffset(BAR_HOME, BASE, BOUNDS)).toEqual(BAR_HOME);
  });

  it('stops the row at the left and right edge of the bounds, not at the viewport', () => {
    expect(clampBarOffset({ x: -5000, y: 0 }, BASE, BOUNDS).x).toBe(-100);
    expect(clampBarOffset({ x: 5000, y: 0 }, BASE, BOUNDS).x).toBe(100);
  });

  it('stops the row at the top and bottom of the bounds', () => {
    expect(clampBarOffset({ x: 0, y: -5000 }, BASE, BOUNDS).y).toBe(BOUNDS.top - BASE.top);
    expect(clampBarOffset({ x: 0, y: 5000 }, BASE, BOUNDS).y).toBe(BOUNDS.bottom - BASE.bottom);
  });

  it('keeps the whole row inside the bounds after any clamp', () => {
    for (const x of [-9999, -1, 0, 1, 9999]) {
      for (const y of [-9999, -1, 0, 1, 9999]) {
        const placed = shiftBarRect(BASE, clampBarOffset({ x, y }, BASE, BOUNDS));
        expect(placed.left).toBeGreaterThanOrEqual(BOUNDS.left);
        expect(placed.right).toBeLessThanOrEqual(BOUNDS.right);
        expect(placed.top).toBeGreaterThanOrEqual(BOUNDS.top);
        expect(placed.bottom).toBeLessThanOrEqual(BOUNDS.bottom);
      }
    }
  });

  it('respects a main area that starts lower, as on the narrow layout with header and navigation above it', () => {
    const narrow = { left: 0, top: 160, right: 500, bottom: 376 };
    const base = { left: 0, top: 320, right: 500, bottom: 370 };

    expect(clampBarOffset({ x: 0, y: -9999 }, base, narrow).y).toBe(-160);
    expect(clampBarOffset({ x: 80, y: 0 }, base, narrow).x).toBe(0);
  });

  it('pulls a saved offset back in after the window got smaller, as after a rotation', () => {
    const rotated = { left: 0, top: 65, right: 500, bottom: 376 };
    const base = { left: 0, top: 320, right: 500, bottom: 370 };

    const placed = shiftBarRect(base, clampBarOffset({ x: 600, y: -100 }, base, rotated));

    expect(placed.right).toBeLessThanOrEqual(rotated.right);
    expect(placed.top).toBeGreaterThanOrEqual(rotated.top);
  });

  it('does not let a row wider than the bounds move sideways, and keeps its top left corner visible', () => {
    const wide = { left: 100, top: 700, right: 1300, bottom: 760 };
    expect(clampBarOffset({ x: 80, y: 0 }, wide, BOUNDS).x).toBe(0);
    expect(clampBarOffset({ x: -80, y: 0 }, wide, BOUNDS).x).toBe(0);
  });

  it('rounds to whole pixels and treats a non-finite value as the default place', () => {
    expect(clampBarOffset({ x: 10.6, y: -20.4 }, BASE, BOUNDS)).toEqual({ x: 11, y: -20 });
    expect(clampBarOffset({ x: Number.NaN, y: Number.POSITIVE_INFINITY }, BASE, BOUNDS)).toEqual(BAR_HOME);
    expect(clampBarOffset({ x: Number.NEGATIVE_INFINITY, y: Number.NaN }, BASE, BOUNDS)).toEqual(BAR_HOME);
  });
});

describe('offsetOf and offsetValue', () => {
  it('reads what offsetValue wrote', () => {
    expect(offsetOf(offsetValue({ x: -120, y: 35 }))).toEqual({ x: -120, y: 35 });
    expect(offsetValue({ x: 3.4, y: -7.6 })).toBe('3,-8');
  });

  it('gives the default place for nothing, garbage and unsafe numbers', () => {
    for (const stored of [null, '', ' ', 'abc', '1', '1,2,3', '1;2', '1.5,2', 'NaN,1', '--1,2', '99999999999999999999,1']) {
      expect(offsetOf(stored)).toEqual(BAR_HOME);
    }
  });

  it('knows the home place', () => {
    expect(isBarHome({ x: 0, y: 0 })).toBe(true);
    expect(isBarHome({ x: 0, y: 1 })).toBe(false);
  });
});

describe('moveOfKey', () => {
  it('turns the four arrow keys into a step and nothing else', () => {
    const step = AssistantBarPosition.KEY_STEP_PX;
    expect(moveOfKey('ArrowLeft')).toEqual({ x: -step, y: 0 });
    expect(moveOfKey('ArrowRight')).toEqual({ x: step, y: 0 });
    expect(moveOfKey('ArrowUp')).toEqual({ x: 0, y: -step });
    expect(moveOfKey('ArrowDown')).toEqual({ x: 0, y: step });
    for (const key of ['Home', 'a', 'Enter', 'constructor', 'toString', '']) {
      expect(moveOfKey(key)).toBeNull();
    }
  });
});

describe('overlayPlacementOf', () => {
  it('opens the overlay above a row at the bottom and gives the room above it', () => {
    expect(overlayPlacementOf(BASE, BOUNDS)).toEqual({ side: 'above', space: BASE.top - BOUNDS.top });
  });

  it('opens it below a row near the top and gives the room below it', () => {
    expect(overlayPlacementOf({ left: 200, top: 100, right: 900, bottom: 160 }, BOUNDS)).toEqual({ side: 'below', space: BOUNDS.bottom - 160 });
  });

  it('never gives a negative room', () => {
    expect(overlayPlacementOf({ left: 0, top: 0, right: 10, bottom: 900 }, BOUNDS)).toEqual({ side: 'above', space: 0 });
  });
});
