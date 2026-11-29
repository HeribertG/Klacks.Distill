// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import {
  gifBytes,
  jpegBytes,
  pngBytes,
  webpExtendedBytes,
  webpLosslessBytes,
  webpLossyBytes,
} from '../../testing/profile-picture.testing';
import { readImageSize } from './image-dimensions.helper';

describe('readImageSize', () => {
  it('reads the size of a PNG, a GIF and a JPEG from the header', () => {
    expect(readImageSize(pngBytes(640, 480), 'png')).toEqual({ width: 640, height: 480 });
    expect(readImageSize(gifBytes(300, 200), 'gif')).toEqual({ width: 300, height: 200 });
    expect(readImageSize(jpegBytes(1024, 768), 'jpeg')).toEqual({ width: 1024, height: 768 });
  });

  it('reads the size of a WebP in all three forms', () => {
    expect(readImageSize(webpLossyBytes(500, 400), 'webp')).toEqual({ width: 500, height: 400 });
    expect(readImageSize(webpLosslessBytes(500, 400), 'webp')).toEqual({ width: 500, height: 400 });
    expect(readImageSize(webpExtendedBytes(30000, 20000), 'webp')).toEqual({ width: 30000, height: 20000 });
  });

  it('reads a very large PNG without overflow', () => {
    expect(readImageSize(pngBytes(70000, 80000), 'png')).toEqual({ width: 70000, height: 80000 });
  });

  it('skips the other segments of a JPEG before the frame header', () => {
    const withComment = Uint8Array.from([0xff, 0xd8, 0xff, 0xfe, 0x00, 0x05, 1, 2, 3, ...Array.from(jpegBytes(111, 222)).slice(2)]);

    expect(readImageSize(withComment, 'jpeg')).toEqual({ width: 111, height: 222 });
  });

  it('gives null for a header that is cut off or has no size', () => {
    expect(readImageSize(pngBytes(10, 10).subarray(0, 20), 'png')).toBeNull();
    expect(readImageSize(gifBytes(10, 10).subarray(0, 8), 'gif')).toBeNull();
    expect(readImageSize(jpegBytes(10, 10).subarray(0, 24), 'jpeg')).toBeNull();
    expect(readImageSize(Uint8Array.from([0xff, 0xd8, 0xff, 0xd9]), 'jpeg')).toBeNull();
    expect(readImageSize(pngBytes(0, 10), 'png')).toBeNull();
    expect(readImageSize(Uint8Array.from([0xff, 0xd8, 0xff, 0x00]), 'jpeg')).toBeNull();
  });

  it('gives null for a WebP with an unknown chunk', () => {
    const unknown = Uint8Array.from(webpLossyBytes(10, 10));
    unknown.set([0x41, 0x42, 0x43, 0x44], 12);

    expect(readImageSize(unknown, 'webp')).toBeNull();
  });
});
