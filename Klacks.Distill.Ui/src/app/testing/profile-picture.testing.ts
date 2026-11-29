// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Test data for the profile picture specs: the first bytes of small PNG, GIF, JPEG and WebP files with a given pixel size (just
 * the headers, no pixels), a File made of them, a decoded picture whose drawing is recorded, and an encoder that replaces
 * the browser (jsdom has no canvas and no createImageBitmap).
 */
import type { Mock } from 'vitest';
import { DecodedImage } from '../domain/models/profile/decoded-image.interface';
import { ImageEncoderService } from '../infrastructure/media/image-encoder.service';

const BYTE = 256;
const ascii = (text: string): number[] => Array.from(text).map((character) => character.charCodeAt(0));
const be = (value: number, length: number): number[] => Array.from({ length }, (_, index) => Math.floor(value / BYTE ** (length - 1 - index)) % BYTE);
const le = (value: number, length: number): number[] => be(value, length).reverse();
const PADDING = 8;
const zeros = (count: number): number[] => new Array<number>(count).fill(0);

export const pngBytes = (width: number, height: number): Uint8Array =>
  Uint8Array.from([0x89, ...ascii('PNG'), 0x0d, 0x0a, 0x1a, 0x0a, ...be(13, 4), ...ascii('IHDR'), ...be(width, 4), ...be(height, 4), ...zeros(PADDING)]);

export const gifBytes = (width: number, height: number): Uint8Array =>
  Uint8Array.from([...ascii('GIF89a'), ...le(width, 2), ...le(height, 2), ...zeros(PADDING)]);

export const jpegBytes = (width: number, height: number): Uint8Array =>
  Uint8Array.from([0xff, 0xd8, 0xff, 0xe0, 0x00, 0x10, ...zeros(14), 0xff, 0xc0, 0x00, 0x11, 0x08, ...be(height, 2), ...be(width, 2), ...zeros(PADDING)]);

export const webpLossyBytes = (width: number, height: number): Uint8Array =>
  Uint8Array.from([...ascii('RIFF'), ...zeros(4), ...ascii('WEBP'), ...ascii('VP8 '), ...zeros(4), ...zeros(3), 0x9d, 0x01, 0x2a, ...le(width, 2), ...le(height, 2), ...zeros(PADDING)]);

export const webpLosslessBytes = (width: number, height: number): Uint8Array =>
  Uint8Array.from([...ascii('RIFF'), ...zeros(4), ...ascii('WEBP'), ...ascii('VP8L'), ...zeros(4), 0x2f, ...le(width - 1 + (height - 1) * 2 ** 14, 4), ...zeros(PADDING)]);

export const webpExtendedBytes = (width: number, height: number): Uint8Array =>
  Uint8Array.from([...ascii('RIFF'), ...zeros(4), ...ascii('WEBP'), ...ascii('VP8X'), ...zeros(4), ...zeros(4), ...le(width - 1, 3), ...le(height - 1, 3), ...zeros(PADDING)]);

export const textBytes = (text: string): Uint8Array => Uint8Array.from(ascii(text));

export const fileOf = (bytes: Uint8Array, name = 'picture.png', type = 'image/png'): File => new File([bytes as BlobPart], name, { type });

export const fileOfSize = (bytes: Uint8Array, size: number, name = 'big.png'): File => {
  const file = fileOf(bytes, name);
  Object.defineProperty(file, 'size', { value: size });
  return file;
};

export interface FakeDecodedImage extends DecodedImage {
  readonly paint: Mock<DecodedImage['paint']>;
  readonly release: Mock<DecodedImage['release']>;
}

export const fakeDecodedImage = (width = 800, height = 600): FakeDecodedImage => ({
  width,
  height,
  paint: vi.fn<DecodedImage['paint']>(() => true),
  release: vi.fn<DecodedImage['release']>(),
});

export const JPEG_BLOB = new Blob([Uint8Array.from([0xff, 0xd8, 0xff, 0xd9])], { type: 'image/jpeg' });

export const fakeEncoder = (image: DecodedImage | null = fakeDecodedImage(), jpeg: Blob | null = JPEG_BLOB) => ({
  provide: ImageEncoderService,
  useValue: { decode: vi.fn().mockResolvedValue(image), toJpeg: vi.fn().mockResolvedValue(jpeg) },
});
