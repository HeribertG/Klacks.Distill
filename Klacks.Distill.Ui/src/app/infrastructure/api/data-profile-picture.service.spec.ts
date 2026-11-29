// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { distillRequestInterceptor } from '../http/distill-request.interceptor';
import { JPEG_BLOB } from '../../testing/profile-picture.testing';
import { DataProfilePictureService } from './data-profile-picture.service';

describe('DataProfilePictureService', () => {
  let api: DataProfilePictureService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([distillRequestInterceptor])), provideHttpClientTesting()] });
    api = TestBed.inject(DataProfilePictureService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('puts the raw JPEG bytes as the body with the media type image/jpeg and the request-guard header', () => {
    let done = false;
    api.upload(JPEG_BLOB).subscribe(() => (done = true));

    const request = http.expectOne('/api/profile/picture');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toBe(JPEG_BLOB);
    expect(request.request.headers.get('Content-Type')).toBe('image/jpeg');
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(done).toBe(true);
  });

  it('deletes the picture', () => {
    let done = false;
    api.remove().subscribe(() => (done = true));

    const request = http.expectOne('/api/profile/picture');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('DELETE');
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(done).toBe(true);
  });
});
