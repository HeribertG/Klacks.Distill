// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CROP_MAX_ZOOM, CROP_MIN_ZOOM, CROP_VIEWPORT_PIXELS } from '../constants/profile-picture.constants';
import { initialView, outputSideOf, panned, regionOf, zoomed } from './crop-view.helper';

const LANDSCAPE = { width: 1000, height: 500 };
const PORTRAIT = { width: 400, height: 800 };

describe('crop view maths', () => {
  it('starts with the whole short side, centred', () => {
    expect(regionOf(LANDSCAPE, initialView(LANDSCAPE))).toEqual({ x: 250, y: 0, side: 500 });
    expect(regionOf(PORTRAIT, initialView(PORTRAIT))).toEqual({ x: 0, y: 200, side: 400 });
  });

  it('zooms in on the centre: the square gets smaller by the zoom', () => {
    const view = zoomed(LANDSCAPE, initialView(LANDSCAPE), 2);

    expect(regionOf(LANDSCAPE, view)).toEqual({ x: 375, y: 125, side: 250 });
  });

  it('holds the zoom between the minimum and the maximum', () => {
    expect(zoomed(LANDSCAPE, initialView(LANDSCAPE), 0.2).zoom).toBe(CROP_MIN_ZOOM);
    expect(zoomed(LANDSCAPE, initialView(LANDSCAPE), 50).zoom).toBe(CROP_MAX_ZOOM);
  });

  it('moves the picture with the drag: dragging right shows what was further left', () => {
    const start = zoomed(LANDSCAPE, initialView(LANDSCAPE), 2);

    const moved = panned(LANDSCAPE, start, CROP_VIEWPORT_PIXELS, 28, 0);

    expect(regionOf(LANDSCAPE, moved).x).toBeCloseTo(375 - 28 * (250 / CROP_VIEWPORT_PIXELS));
    expect(regionOf(LANDSCAPE, moved).y).toBe(125);
  });

  it('never lets the square leave the picture, whatever the drag', () => {
    const start = zoomed(LANDSCAPE, initialView(LANDSCAPE), 2);

    expect(regionOf(LANDSCAPE, panned(LANDSCAPE, start, CROP_VIEWPORT_PIXELS, 100000, 100000))).toEqual({ x: 0, y: 0, side: 250 });
    expect(regionOf(LANDSCAPE, panned(LANDSCAPE, start, CROP_VIEWPORT_PIXELS, -100000, -100000))).toEqual({ x: 750, y: 250, side: 250 });
  });

  it('keeps the square inside the picture when zooming out after a move', () => {
    const corner = panned(LANDSCAPE, zoomed(LANDSCAPE, initialView(LANDSCAPE), 4), CROP_VIEWPORT_PIXELS, 100000, 100000);

    const out = regionOf(LANDSCAPE, zoomed(LANDSCAPE, corner, 1));

    expect(out).toEqual({ x: 0, y: 0, side: 500 });
  });

  it('exports at most 256 pixels and never more than the square holds', () => {
    expect(outputSideOf({ x: 0, y: 0, side: 1200 })).toBe(256);
    expect(outputSideOf({ x: 0, y: 0, side: 100.9 })).toBe(100);
    expect(outputSideOf({ x: 0, y: 0, side: 0.2 })).toBe(1);
  });
});
