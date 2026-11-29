// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { PROFILE_PICTURE_MAX_UPLOAD_BYTES } from '../../domain/constants/profile-picture.constants';
import { fakeDecodedImage } from '../../testing/profile-picture.testing';
import { ImageEncoderService } from './image-encoder.service';

const JPEG = 'image/jpeg';

describe('ImageEncoderService', () => {
  let encoder: ImageEncoderService;

  beforeEach(() => {
    encoder = TestBed.inject(ImageEncoderService);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    vi.unstubAllGlobals();
  });

  const stubToBlob = (sizes: readonly number[], type = JPEG) => {
    const qualities: (number | undefined)[] = [];
    let call = 0;
    vi.spyOn(HTMLCanvasElement.prototype, 'toBlob').mockImplementation((callback, _type, quality) => {
      qualities.push(quality);
      callback(new Blob([new Uint8Array(sizes[Math.min(call++, sizes.length - 1)])], { type }));
    });
    return qualities;
  };

  describe('decode', () => {
    it('opens the file as a picture with its own orientation and reports its size', async () => {
      const bitmap = { width: 640, height: 480, close: vi.fn() };
      const create = vi.fn().mockResolvedValue(bitmap);
      vi.stubGlobal('createImageBitmap', create);
      const file = new File(['x'], 'a.png');

      const image = await encoder.decode(file);

      expect(create).toHaveBeenCalledWith(file, { imageOrientation: 'from-image' });
      expect(image?.width).toBe(640);
      expect(image?.height).toBe(480);
      image?.release();
      expect(bitmap.close).toHaveBeenCalledTimes(1);
    });

    it('gives null when the browser cannot decode the file', async () => {
      vi.stubGlobal('createImageBitmap', vi.fn().mockRejectedValue(new Error('broken')));

      expect(await encoder.decode(new File(['x'], 'a.png'))).toBeNull();
    });

    it('paints the square on a white ground, scaled onto the whole canvas', async () => {
      const bitmap = { width: 640, height: 480, close: vi.fn() };
      vi.stubGlobal('createImageBitmap', vi.fn().mockResolvedValue(bitmap));
      const context = { fillRect: vi.fn(), drawImage: vi.fn(), fillStyle: '', imageSmoothingQuality: '' };
      vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(context as unknown as CanvasRenderingContext2D);
      const canvas = document.createElement('canvas');
      canvas.width = 256;
      canvas.height = 256;

      const image = await encoder.decode(new File(['x'], 'a.png'));
      const painted = image?.paint(canvas, { x: 100, y: 20, side: 400 });

      expect(context.fillStyle).toBe('#ffffff');
      expect(context.fillRect).toHaveBeenCalledWith(0, 0, 256, 256);
      expect(context.drawImage).toHaveBeenCalledWith(bitmap, 100, 20, 400, 400, 0, 0, 256, 256);
      expect(painted).toBe(true);
    });

    it('paints nothing when the canvas has no drawing context', async () => {
      vi.stubGlobal('createImageBitmap', vi.fn().mockResolvedValue({ width: 1, height: 1, close: vi.fn() }));
      vi.spyOn(HTMLCanvasElement.prototype, 'getContext').mockReturnValue(null);

      const image = await encoder.decode(new File(['x'], 'a.png'));

      expect(image?.paint(document.createElement('canvas'), { x: 0, y: 0, side: 1 })).toBe(false);
    });
  });

  describe('toJpeg', () => {
    it('draws the square onto a canvas of at most 256 pixels and encodes it as JPEG with quality 0.85', async () => {
      const qualities = stubToBlob([30_000]);
      const image = fakeDecodedImage();

      const blob = await encoder.toJpeg(image, { x: 10, y: 20, side: 500 });

      expect(blob?.type).toBe(JPEG);
      expect(qualities).toEqual([0.85]);
      const canvas = image.paint.mock.calls[0][0];
      expect([canvas.width, canvas.height]).toEqual([256, 256]);
      expect(image.paint.mock.calls[0][1]).toEqual({ x: 10, y: 20, side: 500 });
    });

    it('does not enlarge a small square', async () => {
      stubToBlob([1000]);
      const image = fakeDecodedImage();

      await encoder.toJpeg(image, { x: 0, y: 0, side: 100 });

      expect(image.paint.mock.calls[0][0].width).toBe(100);
    });

    it('lowers the quality step by step until the bytes fit the limit of the API', async () => {
      const qualities = stubToBlob([PROFILE_PICTURE_MAX_UPLOAD_BYTES + 1, PROFILE_PICTURE_MAX_UPLOAD_BYTES + 1, PROFILE_PICTURE_MAX_UPLOAD_BYTES]);

      const blob = await encoder.toJpeg(fakeDecodedImage(), { x: 0, y: 0, side: 500 });

      expect(blob?.size).toBe(PROFILE_PICTURE_MAX_UPLOAD_BYTES);
      expect(qualities).toEqual([0.85, 0.75, 0.65]);
    });

    it('gives null, and encodes nothing, when the canvas could not be drawn on', async () => {
      const qualities = stubToBlob([1000]);
      const image = fakeDecodedImage();
      image.paint.mockReturnValue(false);

      expect(await encoder.toJpeg(image, { x: 0, y: 0, side: 500 })).toBeNull();
      expect(qualities).toEqual([]);
    });

    it('gives null when no quality fits', async () => {
      stubToBlob([PROFILE_PICTURE_MAX_UPLOAD_BYTES + 1]);

      expect(await encoder.toJpeg(fakeDecodedImage(), { x: 0, y: 0, side: 500 })).toBeNull();
    });

    it('gives null when the browser cannot write JPEG and answers with another type', async () => {
      stubToBlob([1000], 'image/png');

      expect(await encoder.toJpeg(fakeDecodedImage(), { x: 0, y: 0, side: 500 })).toBeNull();
    });
  });
});
