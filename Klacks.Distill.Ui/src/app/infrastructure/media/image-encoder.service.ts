// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The browser side of the profile picture, kept apart so specs can replace it (jsdom has no canvas): decode opens a file as
 * a picture (null when the browser cannot decode it), toJpeg draws the chosen square of it onto a canvas and encodes the
 * canvas as JPEG, from quality 0.85 downward until the bytes fit the limit of the API (null when nothing could be drawn or no quality fits). Drawing
 * onto a canvas and encoding it again drops every piece of metadata and anything else the original file carried.
 * @param file - The chosen picture file
 * @param image - A picture made by decode
 * @param region - The square of the picture to export
 */
import { DOCUMENT, inject, Injectable } from '@angular/core';
import {
  PROFILE_PICTURE_JPEG_QUALITIES,
  PROFILE_PICTURE_MAX_UPLOAD_BYTES,
  PROFILE_PICTURE_MEDIA_TYPE,
} from '../../domain/constants/profile-picture.constants';
import { outputSideOf } from '../../domain/helpers/crop-view.helper';
import { DecodedImage } from '../../domain/models/profile/decoded-image.interface';
import { SquareRegion } from '../../domain/models/profile/square-region.interface';
import { BitmapDecodedImage } from './bitmap-decoded-image';

const ORIENTATION_FROM_IMAGE = 'from-image';
const CANVAS_TAG = 'canvas';

@Injectable({ providedIn: 'root' })
export class ImageEncoderService {
  private readonly document = inject(DOCUMENT);

  async decode(file: Blob): Promise<DecodedImage | null> {
    try {
      return new BitmapDecodedImage(await createImageBitmap(file, { imageOrientation: ORIENTATION_FROM_IMAGE }));
    } catch {
      return null;
    }
  }

  async toJpeg(image: DecodedImage, region: SquareRegion): Promise<Blob | null> {
    const canvas = this.document.createElement(CANVAS_TAG);
    canvas.width = outputSideOf(region);
    canvas.height = canvas.width;
    if (!image.paint(canvas, region)) return null;
    for (const quality of PROFILE_PICTURE_JPEG_QUALITIES) {
      const blob = await this.encode(canvas, quality);
      if (blob !== null && blob.type === PROFILE_PICTURE_MEDIA_TYPE && blob.size <= PROFILE_PICTURE_MAX_UPLOAD_BYTES) return blob;
    }
    return null;
  }

  private encode(canvas: HTMLCanvasElement, quality: number): Promise<Blob | null> {
    return new Promise((resolve) => canvas.toBlob(resolve, PROFILE_PICTURE_MEDIA_TYPE, quality));
  }
}
