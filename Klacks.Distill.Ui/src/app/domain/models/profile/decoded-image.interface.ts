// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ImageSize } from './image-size.interface';
import { SquareRegion } from './square-region.interface';

/**
 * A picture the browser decoded for cropping. paint draws the given square of it, scaled, onto the whole canvas (used by the
 * preview and by the export; false when nothing could be drawn); release gives the decoded pixels back.
 */
export interface DecodedImage extends ImageSize {
  paint(canvas: HTMLCanvasElement, region: SquareRegion): boolean;
  release(): void;
}
