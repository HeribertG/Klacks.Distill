// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { gifBytes, jpegBytes, pngBytes, textBytes, webpLossyBytes } from '../../testing/profile-picture.testing';
import { detectImageKind } from './image-signature.helper';

describe('detectImageKind', () => {
  it('recognises JPEG, PNG, GIF and WebP by their first bytes', () => {
    expect(detectImageKind(jpegBytes(10, 10))).toBe('jpeg');
    expect(detectImageKind(pngBytes(10, 10))).toBe('png');
    expect(detectImageKind(gifBytes(10, 10))).toBe('gif');
    expect(detectImageKind(webpLossyBytes(10, 10))).toBe('webp');
  });

  it('recognises both GIF versions', () => {
    expect(detectImageKind(textBytes('GIF87a'))).toBe('gif');
    expect(detectImageKind(textBytes('GIF89a'))).toBe('gif');
    expect(detectImageKind(textBytes('GIF88a'))).toBeNull();
  });

  it.each([
    ['an SVG', '<svg xmlns="http://www.w3.org/2000/svg"></svg>'],
    ['an HTML page', '<html><script>alert(1)</script></html>'],
    ['plain text', 'a picture'],
    ['a RIFF file that is not WebP', 'RIFF....WAVEfmt '],
    ['an empty file', ''],
  ])('refuses %s, whatever its name says', (_name, text) => {
    expect(detectImageKind(textBytes(text))).toBeNull();
  });

  it('refuses a file that is cut off inside its signature', () => {
    expect(detectImageKind(pngBytes(10, 10).subarray(0, 5))).toBeNull();
    expect(detectImageKind(jpegBytes(10, 10).subarray(0, 2))).toBeNull();
  });
});
