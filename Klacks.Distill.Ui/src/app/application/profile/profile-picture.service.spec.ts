// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PROFILE_PICTURE_MAX_FILE_BYTES, PROFILE_PICTURE_MAX_SIDE_PIXELS } from '../../domain/constants/profile-picture.constants';
import { ProfilePictureErrorKeys } from '../../domain/constants/profile-picture-error-keys.constants';
import { ImageEncoderService } from '../../infrastructure/media/image-encoder.service';
import {
  fakeDecodedImage,
  fakeEncoder,
  fileOf,
  fileOfSize,
  JPEG_BLOB,
  jpegBytes,
  pngBytes,
  textBytes,
} from '../../testing/profile-picture.testing';
import { SessionService } from '../session/session.service';
import { ProfilePictureService } from './profile-picture.service';

const PICTURE = '/api/profile/picture';
const REGION = { x: 10, y: 20, side: 300 };
const noContent = { status: 204, statusText: 'No Content' };
const sessionAnswer = (extra: object) => ({ state: 'SignedIn', passwordMinLength: 12, passwordMaxLength: 128, ...extra });

describe('ProfilePictureService', () => {
  let http: HttpTestingController;
  let session: SessionService;

  const create = (encoder = fakeEncoder(), signedIn = true, infoKnown = true): ProfilePictureService => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), encoder] });
    http = TestBed.inject(HttpTestingController);
    session = TestBed.inject(SessionService);
    session.state.set(signedIn ? 'SignedIn' : 'SignedOut');
    session.profilePictureInfoKnown.set(infoKnown);
    return TestBed.inject(ProfilePictureService);
  };

  const encoderOf = () => TestBed.inject(ImageEncoderService) as unknown as { decode: ReturnType<typeof vi.fn>; toJpeg: ReturnType<typeof vi.fn> };
  const request = (method: string, url: string): Promise<TestRequest> => vi.waitFor(() => http.expectOne({ method, url }));

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
    TestBed.resetTestingModule();
  });

  describe('url', () => {
    it('is null while signed out and without a picture, and the address with the version otherwise', () => {
      const service = create(fakeEncoder(), false);
      expect(service.url()).toBeNull();

      session.state.set('SignedIn');
      expect(service.url()).toBeNull();

      session.setProfilePicture(true, 1764000000000);
      expect(service.url()).toBe('/api/profile/picture?v=1764000000000');

      session.markSignedOut();
      expect(service.url()).toBeNull();
    });
  });

  describe('state after a sign-in', () => {
    it('asks GET /api/session once when the picture state is not known yet', () => {
      const service = create(fakeEncoder(), true, false);
      TestBed.tick();

      http.expectOne('/api/session').flush(sessionAnswer({ hasProfilePicture: true, profilePictureVersion: 42 }));

      expect(service.url()).toBe('/api/profile/picture?v=42');
      TestBed.tick();
    });

    it('asks nothing while signed out or when the state is known already', () => {
      create(fakeEncoder(), false, false);
      TestBed.tick();
      session.state.set('SignedIn');
      session.profilePictureInfoKnown.set(true);
      TestBed.tick();
    });

    it('survives a failed answer: no picture, no second request', () => {
      const service = create(fakeEncoder(), true, false);
      TestBed.tick();

      http.expectOne('/api/session').error(new ProgressEvent('error'), { status: 0, statusText: '' });
      TestBed.tick();

      expect(service.url()).toBeNull();
    });
  });

  describe('prepare', () => {
    it('hands back the decoded picture of a good file and sends nothing', async () => {
      const image = fakeDecodedImage();
      const service = create(fakeEncoder(image));

      expect(await service.prepare(fileOf(pngBytes(800, 600)))).toEqual({ image });
    });

    it('refuses a file over 5 MB without reading or decoding it', async () => {
      const service = create();

      expect(await service.prepare(fileOfSize(pngBytes(10, 10), PROFILE_PICTURE_MAX_FILE_BYTES + 1))).toEqual({ errorKey: ProfilePictureErrorKeys.SIZE });
      expect(encoderOf().decode).not.toHaveBeenCalled();
    });

    it('refuses an SVG that calls itself a PNG, judged by its first bytes', async () => {
      const service = create();

      const outcome = await service.prepare(fileOf(textBytes('<svg xmlns="http://www.w3.org/2000/svg"></svg>'), 'picture.png', 'image/png'));

      expect(outcome).toEqual({ errorKey: ProfilePictureErrorKeys.TYPE });
      expect(encoderOf().decode).not.toHaveBeenCalled();
    });

    it('refuses a picture with a side over the limit before decoding it', async () => {
      const service = create();

      expect(await service.prepare(fileOf(jpegBytes(PROFILE_PICTURE_MAX_SIDE_PIXELS + 1, 100)))).toEqual({ errorKey: ProfilePictureErrorKeys.DIMENSIONS });
      expect(encoderOf().decode).not.toHaveBeenCalled();
    });

    it('decodes the bytes it has checked, typed by what they are and not by what the file calls itself', async () => {
      const service = create(fakeEncoder(fakeDecodedImage()));

      await service.prepare(fileOf(jpegBytes(10, 10), 'photo.bin', 'application/octet-stream'));

      const decoded = encoderOf().decode.mock.calls[0][0] as Blob;
      expect(decoded).toBeInstanceOf(Blob);
      expect(decoded.type).toBe('image/jpeg');
      expect(decoded.size).toBe(jpegBytes(10, 10).length);
    });

    it('refuses a picture with too many pixels in all although no side is over the limit, before decoding', async () => {
      const service = create();

      expect(await service.prepare(fileOf(pngBytes(10000, 5000)))).toEqual({ errorKey: ProfilePictureErrorKeys.DIMENSIONS });
      expect(await service.prepare(fileOf(pngBytes(9000, 4000)))).toHaveProperty('image');
      expect(encoderOf().decode).toHaveBeenCalledTimes(1);
    });

    it('refuses a file the browser cannot decode', async () => {
      const service = create(fakeEncoder(null));

      expect(await service.prepare(fileOf(pngBytes(10, 10)))).toEqual({ errorKey: ProfilePictureErrorKeys.UNREADABLE });
    });

    it('refuses a file that cannot be read, and one whose decoded size is over the limit (and gives the pixels back)', async () => {
      const big = fakeDecodedImage(PROFILE_PICTURE_MAX_SIDE_PIXELS + 1, 10);
      const service = create(fakeEncoder(big));
      const failing = vi.spyOn(FileReader.prototype, 'readAsArrayBuffer').mockImplementationOnce(function (this: FileReader) {
        this.onerror?.call(this, new ProgressEvent('error') as ProgressEvent<FileReader>);
      });

      expect(await service.prepare(fileOf(pngBytes(10, 10)))).toEqual({ errorKey: ProfilePictureErrorKeys.UNREADABLE });
      expect(failing).toHaveBeenCalledTimes(1);
      expect(await service.prepare(fileOf(pngBytes(10, 10)))).toEqual({ errorKey: ProfilePictureErrorKeys.DIMENSIONS });
      expect(big.release).toHaveBeenCalledTimes(1);
    });
  });

  describe('apply', () => {
    it('sends the exported JPEG, then asks the session for the new version, so the address changes', async () => {
      const image = fakeDecodedImage();
      const service = create(fakeEncoder(image));
      session.setProfilePicture(true, 100);

      const result = service.apply(image, REGION);
      const put = await request('PUT', PICTURE);
      expect(put.request.body).toBe(JPEG_BLOB);
      put.flush(null, noContent);
      (await request('GET', '/api/session')).flush(sessionAnswer({ hasProfilePicture: true, profilePictureVersion: 200 }));

      expect(await result).toEqual({ ok: true });
      expect(encoderOf().toJpeg).toHaveBeenCalledWith(image, REGION);
      expect(service.url()).toBe('/api/profile/picture?v=200');
    });

    it('shows the new picture also when the session answer fails after a good upload', async () => {
      const image = fakeDecodedImage();
      const service = create(fakeEncoder(image));
      session.setProfilePicture(true, 100);

      const result = service.apply(image, REGION);
      (await request('PUT', PICTURE)).flush(null, noContent);
      (await request('GET', '/api/session')).error(new ProgressEvent('error'), { status: 0, statusText: '' });

      expect(await result).toEqual({ ok: true });
      const before = Date.now();
      expect(Number(new URL(service.url() ?? '', 'http://x').searchParams.get('v'))).toBeGreaterThanOrEqual(before);
      expect(Number(new URL(service.url() ?? '', 'http://x').searchParams.get('v'))).toBeGreaterThan(101);
    });

    it('answers with the unreadable text, and nothing is sent, when the export throws', async () => {
      const image = fakeDecodedImage();
      const service = create(fakeEncoder(image));
      encoderOf().toJpeg.mockRejectedValueOnce(new Error('canvas gone'));

      expect(await service.apply(image, REGION)).toEqual({ ok: false, errorKey: ProfilePictureErrorKeys.UNREADABLE });
    });

    it('does not send anything when the picture cannot be exported', async () => {
      const image = fakeDecodedImage();
      const service = create(fakeEncoder(image, null));

      expect(await service.apply(image, REGION)).toEqual({ ok: false, errorKey: ProfilePictureErrorKeys.UNREADABLE });
    });

    it.each([
      [400, ProfilePictureErrorKeys.REJECTED],
      [415, ProfilePictureErrorKeys.REJECTED],
      [413, ProfilePictureErrorKeys.TOO_LARGE],
      [0, 'errors.unreachable'],
      [500, 'errors.generic'],
      [403, 'errors.generic'],
      [401, null],
    ])('answers a %s of the server with the key %s and keeps the picture', async (status, errorKey) => {
      const image = fakeDecodedImage();
      const service = create(fakeEncoder(image));
      session.setProfilePicture(true, 100);

      const result = service.apply(image, REGION);
      (await request('PUT', PICTURE)).flush(null, { status, statusText: 'x' });

      expect(await result).toEqual({ ok: false, errorKey });
      expect(service.url()).toBe('/api/profile/picture?v=100');
    });
  });

  describe('remove', () => {
    it('deletes the picture and shows none afterwards, without a request for it', async () => {
      const service = create();
      session.setProfilePicture(true, 100);

      const result = service.remove();
      (await request('DELETE', PICTURE)).flush(null, noContent);

      expect(await result).toEqual({ ok: true });
      expect(service.url()).toBeNull();
    });

    it('keeps the picture when the deletion fails and says why', async () => {
      const service = create();
      session.setProfilePicture(true, 100);

      const result = service.remove();
      (await request('DELETE', PICTURE)).error(new ProgressEvent('error'), { status: 0, statusText: '' });

      expect(await result).toEqual({ ok: false, errorKey: 'errors.unreachable' });
      expect(service.url()).toBe('/api/profile/picture?v=100');
    });
  });
});
