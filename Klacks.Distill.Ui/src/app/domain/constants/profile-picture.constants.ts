// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
import { ImageKind } from '../models/profile/image-kind.type';

const BYTES_PER_KILOBYTE = 1024;
const PIXELS_PER_MEGAPIXEL = 1_000_000;
const KILOBYTES_PER_MEGABYTE = 1024;

export const PROFILE_PICTURE_MAX_FILE_MEGABYTES = 5;
export const PROFILE_PICTURE_MAX_FILE_BYTES = PROFILE_PICTURE_MAX_FILE_MEGABYTES * KILOBYTES_PER_MEGABYTE * BYTES_PER_KILOBYTE;
export const PROFILE_PICTURE_MAX_UPLOAD_KILOBYTES = 256;
export const PROFILE_PICTURE_MAX_UPLOAD_BYTES = PROFILE_PICTURE_MAX_UPLOAD_KILOBYTES * BYTES_PER_KILOBYTE;
export const PROFILE_PICTURE_MAX_SIDE_PIXELS = 12000;
export const PROFILE_PICTURE_MAX_MEGAPIXELS = 40;
export const PROFILE_PICTURE_MAX_PIXELS = PROFILE_PICTURE_MAX_MEGAPIXELS * PIXELS_PER_MEGAPIXEL;
export const PROFILE_PICTURE_OUTPUT_SIDE_PIXELS = 256;
export const PROFILE_PICTURE_SOURCE_MEDIA_TYPES: Readonly<Record<ImageKind, string>> = {
  jpeg: 'image/jpeg',
  png: 'image/png',
  gif: 'image/gif',
  webp: 'image/webp',
};
export const PROFILE_PICTURE_JPEG_QUALITIES: readonly number[] = [0.85, 0.75, 0.65, 0.55, 0.45];
export const PROFILE_PICTURE_MEDIA_TYPE = 'image/jpeg';
export const PROFILE_PICTURE_ACCEPT = 'image/jpeg,image/png,image/gif,image/webp';
export const PROFILE_PICTURE_BACKGROUND = '#ffffff';

export const PROFILE_PICTURE_PREVIEW_PIXELS = 200;
export const PROFILE_PICTURE_PREVIEW_ICON_PIXELS = 96;
export const PROFILE_PICTURE_NAV_PIXELS = 40;
export const PROFILE_PICTURE_NAV_ICON_PIXELS = 24;

export const PROFILE_PICTURE_HINT_PARAMS = {
  size: PROFILE_PICTURE_MAX_FILE_MEGABYTES,
  pixels: PROFILE_PICTURE_MAX_SIDE_PIXELS,
  megapixels: PROFILE_PICTURE_MAX_MEGAPIXELS,
} as const;

export const CROP_VIEWPORT_PIXELS = 280;
export const CROP_MIN_ZOOM = 1;
export const CROP_MAX_ZOOM = 4;
export const CROP_ZOOM_STEP = 0.1;
export const CROP_CENTER_FRACTION = 0.5;
export const POINTER_PRIMARY_BUTTON = 0;
export const CROP_KEYS = {
  left: 'ArrowLeft',
  right: 'ArrowRight',
  up: 'ArrowUp',
  down: 'ArrowDown',
  zoomIn: ['+', '='],
  zoomOut: ['-', '_'],
} as const;
export const CROP_KEY_MOVE_PIXELS = 10;
export const CROP_ZOOM_SLIDER_STEP = 0.01;
export const PERCENT = 100;
