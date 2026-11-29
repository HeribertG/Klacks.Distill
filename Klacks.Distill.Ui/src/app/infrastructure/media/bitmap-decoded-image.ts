// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A picture decoded by the browser (ImageBitmap; an animated GIF gives its first frame). paint fills the canvas white first
 * (a transparent picture gets a white ground, a JPEG has no transparency) and then draws the square region scaled onto it;
 * it answers false when the canvas has no drawing context.
 * @param bitmap - The decoded picture; release closes it
 */
import { PROFILE_PICTURE_BACKGROUND } from '../../domain/constants/profile-picture.constants';
import { DecodedImage } from '../../domain/models/profile/decoded-image.interface';
import { SquareRegion } from '../../domain/models/profile/square-region.interface';

const CONTEXT_KIND = '2d';
const SMOOTHING_QUALITY = 'high';

export class BitmapDecodedImage implements DecodedImage {
  readonly width: number;
  readonly height: number;

  constructor(private readonly bitmap: ImageBitmap) {
    this.width = bitmap.width;
    this.height = bitmap.height;
  }

  paint(canvas: HTMLCanvasElement, region: SquareRegion): boolean {
    const context = canvas.getContext(CONTEXT_KIND);
    if (context === null) return false;
    context.imageSmoothingQuality = SMOOTHING_QUALITY;
    context.fillStyle = PROFILE_PICTURE_BACKGROUND;
    context.fillRect(0, 0, canvas.width, canvas.height);
    context.drawImage(this.bitmap, region.x, region.y, region.side, region.side, 0, 0, canvas.width, canvas.height);
    return true;
  }

  release(): void {
    this.bitmap.close();
  }
}
