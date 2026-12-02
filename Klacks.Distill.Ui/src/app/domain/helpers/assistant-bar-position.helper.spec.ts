// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { AssistantBarPosition } from '../constants/assistant-bar-position.constants';
import { AssistantBarRect } from '../models/assistant/assistant-bar-rect.interface';
import { BAR_HOME, clampBarOffset, isBarHome, moveOfKey, offsetOf, offsetValue, overlaySideOf, shiftBarRect } from './assistant-bar-position.helper';

const VIEWPORT = { width: 1000, height: 800 };
const BASE: AssistantBarRect = { left: 200, top: 700, right: 900, bottom: 760 };

describe('clampBarOffset', () => {
  it('keeps an offset that fits', () => {
    expect(clampBarOffset({ x: -50, y: -300 }, BASE, VIEWPORT)).toEqual({ x: -50, y: -300 });
    expect(clampBarOffset(BAR_HOME, BASE, VIEWPORT)).toEqual(BAR_HOME);
  });

  it('stops the row at the left and right edge of the viewport', () => {
    expect(clampBarOffset({ x: -5000, y: 0 }, BASE, VIEWPORT).x).toBe(-200);
    expect(clampBarOffset({ x: 5000, y: 0 }, BASE, VIEWPORT).x).toBe(100);
  });

  it('stops the row below the header and above the footer', () => {
    expect(clampBarOffset({ x: 0, y: -5000 }, BASE, VIEWPORT).y).toBe(AssistantBarPosition.TOP_INSET_PX - BASE.top);
    expect(clampBarOffset({ x: 0, y: 5000 }, BASE, VIEWPORT).y).toBe(VIEWPORT.height - AssistantBarPosition.BOTTOM_INSET_PX - BASE.bottom);
  });

  it('keeps the whole row inside the viewport after any clamp', () => {
    for (const x of [-9999, -1, 0, 1, 9999]) {
      for (const y of [-9999, -1, 0, 1, 9999]) {
        const placed = shiftBarRect(BASE, clampBarOffset({ x, y }, BASE, VIEWPORT));
        expect(placed.left).toBeGreaterThanOrEqual(0);
        expect(placed.right).toBeLessThanOrEqual(VIEWPORT.width);
        expect(placed.top).toBeGreaterThanOrEqual(AssistantBarPosition.TOP_INSET_PX);
        expect(placed.bottom).toBeLessThanOrEqual(VIEWPORT.height - AssistantBarPosition.BOTTOM_INSET_PX);
      }
    }
  });

  it('pulls a saved offset back in after the window got smaller, as after a rotation', () => {
    const saved = { x: 600, y: -100 };
    const rotated = { width: 500, height: 400 };
    const base = { left: 0, top: 330, right: 500, bottom: 390 };

    const clamped = clampBarOffset(saved, base, rotated);
    const placed = shiftBarRect(base, clamped);

    expect(placed.right).toBeLessThanOrEqual(rotated.width);
    expect(placed.top).toBeGreaterThanOrEqual(AssistantBarPosition.TOP_INSET_PX);
  });

  it('does not let a row wider than the viewport move sideways, and keeps its top left corner visible', () => {
    const wide = { left: 0, top: 700, right: 1200, bottom: 760 };
    expect(clampBarOffset({ x: 80, y: 0 }, wide, VIEWPORT).x).toBe(0);
    expect(clampBarOffset({ x: -80, y: 0 }, wide, VIEWPORT).x).toBe(0);
  });

  it('rounds to whole pixels and treats a non-finite value as the default place', () => {
    expect(clampBarOffset({ x: 10.6, y: -20.4 }, BASE, VIEWPORT)).toEqual({ x: 11, y: -20 });
    expect(clampBarOffset({ x: Number.NaN, y: Number.POSITIVE_INFINITY }, BASE, VIEWPORT)).toEqual(BAR_HOME);
    expect(clampBarOffset({ x: Number.NEGATIVE_INFINITY, y: Number.NaN }, BASE, VIEWPORT)).toEqual(BAR_HOME);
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

describe('overlaySideOf', () => {
  it('opens the overlay above a row at the bottom and below a row near the top', () => {
    expect(overlaySideOf(BASE, VIEWPORT)).toBe('above');
    expect(overlaySideOf({ left: 200, top: 80, right: 900, bottom: 140 }, VIEWPORT)).toBe('below');
  });
});

describe('layout insets', () => {
  const layout = readFileSync(join(resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', 'presentation', 'surface'), '_layout.scss'), 'utf8');
  const pixels = (name: string): number => Number(new RegExp(`\\$${name}:\\s*(\\d+)px`).exec(layout)?.[1]);

  it('are the header and the footer height of the shell', () => {
    expect(AssistantBarPosition.TOP_INSET_PX).toBe(pixels('header-height'));
    expect(AssistantBarPosition.BOTTOM_INSET_PX).toBe(pixels('footer-height'));
  });
});
