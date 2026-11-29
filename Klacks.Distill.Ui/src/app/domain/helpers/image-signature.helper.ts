// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells the kind of a picture from its first bytes (JPEG, PNG, GIF, WebP), never from the name or the declared type of the
 * file; null for anything else (SVG, HTML, text, an empty file). asciiAt reads a text tag out of the bytes.
 * @param bytes - The start of the file, at least 12 bytes where the file has them
 */
import {
  GIF_SIGNATURE_PREFIX,
  GIF_SIGNATURE_VERSIONS,
  JPEG_SIGNATURE,
  PNG_SIGNATURE,
  RIFF_TAG,
  WEBP_TAG,
  WEBP_TAG_OFFSET,
} from '../constants/image-signatures.constants';
import { ImageKind } from '../models/profile/image-kind.type';

const GIF_VERSION_LENGTH = 2;

const startsWith = (bytes: Uint8Array, signature: readonly number[]): boolean =>
  bytes.length >= signature.length && signature.every((value, index) => bytes[index] === value);

export const asciiAt = (bytes: Uint8Array, offset: number, length: number): string =>
  String.fromCharCode(...Array.from(bytes.subarray(offset, offset + length)));

export function detectImageKind(bytes: Uint8Array): ImageKind | null {
  if (startsWith(bytes, JPEG_SIGNATURE)) return 'jpeg';
  if (startsWith(bytes, PNG_SIGNATURE)) return 'png';
  const gifTag = asciiAt(bytes, 0, GIF_SIGNATURE_PREFIX.length + GIF_VERSION_LENGTH);
  if (gifTag.startsWith(GIF_SIGNATURE_PREFIX) && GIF_SIGNATURE_VERSIONS.includes(gifTag.slice(GIF_SIGNATURE_PREFIX.length))) return 'gif';
  if (asciiAt(bytes, 0, RIFF_TAG.length) === RIFF_TAG && asciiAt(bytes, WEBP_TAG_OFFSET, WEBP_TAG.length) === WEBP_TAG) return 'webp';
  return null;
}
