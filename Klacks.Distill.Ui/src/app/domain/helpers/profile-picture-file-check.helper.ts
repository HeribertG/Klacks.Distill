// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The checks of a chosen picture file before anything decodes it. fileSizeError says whether the file is too big (checked
 * from the size alone, before the file is read); fileContentError checks the first bytes (only JPEG, PNG, GIF and WebP, never
 * SVG or anything else, whatever the name or declared type says) and the pixel size from the header (a side over the limit
 * would use a lot of memory, and so would too many pixels in all). imageSizeError applies the two pixel limits to a size read
 * from a header or from a decoded picture. Each returns the i18n key of the refusal, or null when the file may go on.
 * @param size - Size of the file in bytes
 * @param bytes - The whole file
 * @param size - Width and height of the picture in pixels
 */
import {
  PROFILE_PICTURE_MAX_FILE_BYTES,
  PROFILE_PICTURE_MAX_PIXELS,
  PROFILE_PICTURE_MAX_SIDE_PIXELS,
} from '../constants/profile-picture.constants';
import { ProfilePictureErrorKeys } from '../constants/profile-picture-error-keys.constants';
import { ImageSize } from '../models/profile/image-size.interface';
import { readImageSize } from './image-dimensions.helper';
import { detectImageKind } from './image-signature.helper';

export function fileSizeError(size: number): string | null {
  return size > PROFILE_PICTURE_MAX_FILE_BYTES ? ProfilePictureErrorKeys.SIZE : null;
}

export function imageSizeError(size: ImageSize): string | null {
  const tooLong = Math.max(size.width, size.height) > PROFILE_PICTURE_MAX_SIDE_PIXELS;
  return tooLong || size.width * size.height > PROFILE_PICTURE_MAX_PIXELS ? ProfilePictureErrorKeys.DIMENSIONS : null;
}

export function fileContentError(bytes: Uint8Array): string | null {
  const kind = detectImageKind(bytes);
  if (kind === null) return ProfilePictureErrorKeys.TYPE;
  const size = readImageSize(bytes, kind);
  if (size === null) return ProfilePictureErrorKeys.UNREADABLE;
  return imageSizeError(size);
}
