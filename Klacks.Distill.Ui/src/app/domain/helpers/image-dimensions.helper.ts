// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the pixel size of a picture from its header, before anything decodes it (a small file can hold a huge picture).
 * Null when the header is cut off or damaged.
 * @param bytes - The whole file
 * @param kind - The kind found by detectImageKind
 */
import {
  BYTE_MASK,
  BYTES_PER_UINT16,
  BYTES_PER_UINT24,
  BYTES_PER_UINT32,
  GIF_SIZE_OFFSET,
  JPEG_END_OF_IMAGE,
  JPEG_FIRST_MARKER_OFFSET,
  JPEG_FRAME_HEIGHT_OFFSET,
  JPEG_FRAME_WIDTH_OFFSET,
  JPEG_MARKER_HEADER_BYTES,
  JPEG_MARKER_PREFIX,
  JPEG_NOT_FRAME_MARKERS,
  JPEG_SOF_FIRST,
  JPEG_SOF_LAST,
  JPEG_STANDALONE_FIRST,
  JPEG_STANDALONE_LAST,
  JPEG_START_OF_SCAN,
  JPEG_TEMPORARY_MARKER,
  PNG_SIZE_OFFSET,
  WEBP_CHUNK_OFFSET,
  WEBP_EXTENDED_SIZE_OFFSET,
  WEBP_EXTENDED_TAG,
  WEBP_LOSSLESS_BITS,
  WEBP_LOSSLESS_SIZE_OFFSET,
  WEBP_LOSSLESS_TAG,
  WEBP_LOSSY_MASK,
  WEBP_LOSSY_SIZE_OFFSET,
  WEBP_LOSSY_TAG,
} from '../constants/image-signatures.constants';
import { ImageKind } from '../models/profile/image-kind.type';
import { ImageSize } from '../models/profile/image-size.interface';
import { asciiAt } from './image-signature.helper';

const BYTE_RADIX = BYTE_MASK + 1;

const bigEndian = (bytes: Uint8Array, offset: number, length: number): number =>
  Array.from(bytes.subarray(offset, offset + length)).reduce((sum, value) => sum * BYTE_RADIX + value, 0);

const littleEndian = (bytes: Uint8Array, offset: number, length: number): number =>
  Array.from(bytes.subarray(offset, offset + length)).reduceRight((sum, value) => sum * BYTE_RADIX + value, 0);

const sized = (bytes: Uint8Array, end: number, size: ImageSize): ImageSize | null =>
  bytes.length >= end && size.width > 0 && size.height > 0 ? size : null;

const pngSize = (bytes: Uint8Array): ImageSize | null =>
  sized(bytes, PNG_SIZE_OFFSET + 2 * BYTES_PER_UINT32, {
    width: bigEndian(bytes, PNG_SIZE_OFFSET, BYTES_PER_UINT32),
    height: bigEndian(bytes, PNG_SIZE_OFFSET + BYTES_PER_UINT32, BYTES_PER_UINT32),
  });

const gifSize = (bytes: Uint8Array): ImageSize | null =>
  sized(bytes, GIF_SIZE_OFFSET + 2 * BYTES_PER_UINT16, {
    width: littleEndian(bytes, GIF_SIZE_OFFSET, BYTES_PER_UINT16),
    height: littleEndian(bytes, GIF_SIZE_OFFSET + BYTES_PER_UINT16, BYTES_PER_UINT16),
  });

const webpSize = (bytes: Uint8Array): ImageSize | null => {
  const chunk = asciiAt(bytes, WEBP_CHUNK_OFFSET, WEBP_LOSSY_TAG.length);
  if (chunk === WEBP_LOSSY_TAG) {
    return sized(bytes, WEBP_LOSSY_SIZE_OFFSET + 2 * BYTES_PER_UINT16, {
      width: littleEndian(bytes, WEBP_LOSSY_SIZE_OFFSET, BYTES_PER_UINT16) & WEBP_LOSSY_MASK,
      height: littleEndian(bytes, WEBP_LOSSY_SIZE_OFFSET + BYTES_PER_UINT16, BYTES_PER_UINT16) & WEBP_LOSSY_MASK,
    });
  }
  if (chunk === WEBP_LOSSLESS_TAG) {
    const bits = littleEndian(bytes, WEBP_LOSSLESS_SIZE_OFFSET, BYTES_PER_UINT32);
    const mask = (1 << WEBP_LOSSLESS_BITS) - 1;
    return sized(bytes, WEBP_LOSSLESS_SIZE_OFFSET + BYTES_PER_UINT32, {
      width: (bits & mask) + 1,
      height: ((bits >>> WEBP_LOSSLESS_BITS) & mask) + 1,
    });
  }
  if (chunk === WEBP_EXTENDED_TAG) {
    return sized(bytes, WEBP_EXTENDED_SIZE_OFFSET + 2 * BYTES_PER_UINT24, {
      width: littleEndian(bytes, WEBP_EXTENDED_SIZE_OFFSET, BYTES_PER_UINT24) + 1,
      height: littleEndian(bytes, WEBP_EXTENDED_SIZE_OFFSET + BYTES_PER_UINT24, BYTES_PER_UINT24) + 1,
    });
  }
  return null;
};

const isFrameMarker = (marker: number): boolean =>
  marker >= JPEG_SOF_FIRST && marker <= JPEG_SOF_LAST && !JPEG_NOT_FRAME_MARKERS.includes(marker);

const hasNoLength = (marker: number): boolean =>
  marker === JPEG_TEMPORARY_MARKER || (marker >= JPEG_STANDALONE_FIRST && marker <= JPEG_STANDALONE_LAST);

const jpegSize = (bytes: Uint8Array): ImageSize | null => {
  let position = JPEG_FIRST_MARKER_OFFSET;
  while (position + JPEG_MARKER_HEADER_BYTES <= bytes.length) {
    if (bytes[position] !== JPEG_MARKER_PREFIX) return null;
    const marker = bytes[position + 1];
    if (marker === JPEG_MARKER_PREFIX) {
      position += 1;
    } else if (hasNoLength(marker)) {
      position += JPEG_MARKER_HEADER_BYTES;
    } else if (marker === JPEG_START_OF_SCAN || marker === JPEG_END_OF_IMAGE) {
      return null;
    } else if (isFrameMarker(marker)) {
      return sized(bytes, position + JPEG_FRAME_WIDTH_OFFSET + BYTES_PER_UINT16, {
        width: bigEndian(bytes, position + JPEG_FRAME_WIDTH_OFFSET, BYTES_PER_UINT16),
        height: bigEndian(bytes, position + JPEG_FRAME_HEIGHT_OFFSET, BYTES_PER_UINT16),
      });
    } else {
      position += JPEG_MARKER_HEADER_BYTES + bigEndian(bytes, position + JPEG_MARKER_HEADER_BYTES, BYTES_PER_UINT16);
    }
  }
  return null;
};

export function readImageSize(bytes: Uint8Array, kind: ImageKind): ImageSize | null {
  if (kind === 'png') return pngSize(bytes);
  if (kind === 'gif') return gifSize(bytes);
  if (kind === 'webp') return webpSize(bytes);
  return jpegSize(bytes);
}
