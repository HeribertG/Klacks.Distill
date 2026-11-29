// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The maths of the crop dialog, with no browser in it. The view is the zoom and the centre of the visible square (as a
 * fraction of the picture); the visible square has the short side of the picture divided by the zoom and never leaves the
 * picture. initialView shows the whole short side centred; regionOf turns a view into the square of picture pixels;
 * panned moves the picture by screen pixels of the viewport; zoomed sets the zoom; outputSideOf is the side of the exported
 * picture (never larger than the square itself, so nothing is stretched).
 * @param size - Pixel size of the decoded picture
 * @param view - The current view
 * @param viewportPixels - Side of the square viewport on the screen
 * @param deltaX - Screen pixels the picture was dragged to the right
 * @param deltaY - Screen pixels the picture was dragged down
 * @param zoom - The wanted zoom; it is held between the minimum and the maximum
 */
import { CROP_CENTER_FRACTION, CROP_MAX_ZOOM, CROP_MIN_ZOOM, PROFILE_PICTURE_OUTPUT_SIDE_PIXELS } from '../constants/profile-picture.constants';
import { CropView } from '../models/profile/crop-view.interface';
import { ImageSize } from '../models/profile/image-size.interface';
import { SquareRegion } from '../models/profile/square-region.interface';

const HALF = 2;

const clamp = (value: number, low: number, high: number): number => Math.min(high, Math.max(low, value));

const sideAt = (size: ImageSize, zoom: number): number => Math.min(size.width, size.height) / zoom;

const centreRange = (extent: number, side: number): readonly [number, number] => [side / HALF / extent, 1 - side / HALF / extent];

const fitted = (size: ImageSize, view: CropView): CropView => {
  const zoom = clamp(view.zoom, CROP_MIN_ZOOM, CROP_MAX_ZOOM);
  const side = sideAt(size, zoom);
  const [lowX, highX] = centreRange(size.width, side);
  const [lowY, highY] = centreRange(size.height, side);
  return { zoom, centerX: clamp(view.centerX, lowX, highX), centerY: clamp(view.centerY, lowY, highY) };
};

export const initialView = (size: ImageSize): CropView => fitted(size, { zoom: CROP_MIN_ZOOM, centerX: CROP_CENTER_FRACTION, centerY: CROP_CENTER_FRACTION });

export function regionOf(size: ImageSize, view: CropView): SquareRegion {
  const fit = fitted(size, view);
  const side = sideAt(size, fit.zoom);
  return { x: fit.centerX * size.width - side / HALF, y: fit.centerY * size.height - side / HALF, side };
}

export function panned(size: ImageSize, view: CropView, viewportPixels: number, deltaX: number, deltaY: number): CropView {
  const fit = fitted(size, view);
  const picturePixelsPerScreenPixel = sideAt(size, fit.zoom) / viewportPixels;
  return fitted(size, {
    zoom: fit.zoom,
    centerX: fit.centerX - (deltaX * picturePixelsPerScreenPixel) / size.width,
    centerY: fit.centerY - (deltaY * picturePixelsPerScreenPixel) / size.height,
  });
}

export const zoomed = (size: ImageSize, view: CropView, zoom: number): CropView => fitted(size, { ...view, zoom });

export const outputSideOf = (region: SquareRegion): number =>
  Math.max(1, Math.min(PROFILE_PICTURE_OUTPUT_SIDE_PIXELS, Math.floor(region.side)));
