// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PROFILE_PICTURE_MAX_FILE_BYTES, PROFILE_PICTURE_MAX_SIDE_PIXELS } from '../constants/profile-picture.constants';
import { ProfilePictureErrorKeys } from '../constants/profile-picture-error-keys.constants';
import { jpegBytes, pngBytes, textBytes } from '../../testing/profile-picture.testing';
import { fileContentError, fileSizeError, imageSizeError } from './profile-picture-file-check.helper';

describe('fileSizeError', () => {
  it('lets a file of exactly 5 MB through and refuses one byte more', () => {
    expect(fileSizeError(PROFILE_PICTURE_MAX_FILE_BYTES)).toBeNull();
    expect(fileSizeError(PROFILE_PICTURE_MAX_FILE_BYTES + 1)).toBe(ProfilePictureErrorKeys.SIZE);
  });
});

describe('fileContentError', () => {
  it('lets a picture of a good size through', () => {
    expect(fileContentError(jpegBytes(4000, 3000))).toBeNull();
    expect(fileContentError(pngBytes(PROFILE_PICTURE_MAX_SIDE_PIXELS, 10))).toBeNull();
  });

  it('refuses every other kind of file, an SVG included', () => {
    expect(fileContentError(textBytes('<svg></svg>'))).toBe(ProfilePictureErrorKeys.TYPE);
    expect(fileContentError(textBytes(''))).toBe(ProfilePictureErrorKeys.TYPE);
  });

  it('refuses a picture with a side over the limit', () => {
    expect(fileContentError(pngBytes(PROFILE_PICTURE_MAX_SIDE_PIXELS + 1, 10))).toBe(ProfilePictureErrorKeys.DIMENSIONS);
    expect(fileContentError(jpegBytes(10, PROFILE_PICTURE_MAX_SIDE_PIXELS + 1))).toBe(ProfilePictureErrorKeys.DIMENSIONS);
  });

  it('refuses a picture with too many pixels in all, although no side is over the limit', () => {
    expect(fileContentError(pngBytes(10000, 5000))).toBe(ProfilePictureErrorKeys.DIMENSIONS);
    expect(fileContentError(pngBytes(8000, 5000))).toBeNull();
    expect(fileContentError(pngBytes(8001, 5000))).toBe(ProfilePictureErrorKeys.DIMENSIONS);
  });

  it('refuses a picture whose header has no readable size', () => {
    expect(fileContentError(pngBytes(10, 10).subarray(0, 12))).toBe(ProfilePictureErrorKeys.UNREADABLE);
  });
});

describe('imageSizeError', () => {
  it('allows 40 million pixels and a side of 12000, and refuses more of either', () => {
    expect(imageSizeError({ width: 8000, height: 5000 })).toBeNull();
    expect(imageSizeError({ width: 12000, height: 3333 })).toBeNull();
    expect(imageSizeError({ width: 8000, height: 5001 })).toBe(ProfilePictureErrorKeys.DIMENSIONS);
    expect(imageSizeError({ width: 12001, height: 10 })).toBe(ProfilePictureErrorKeys.DIMENSIONS);
  });
});
