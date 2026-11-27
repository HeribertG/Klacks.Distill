// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { PipelineStatus } from '../../domain/models/pipeline/pipeline-status.interface';
import { DataPipelineService } from './data-pipeline.service';

describe('DataPipelineService', () => {
  let service: DataPipelineService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(DataPipelineService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('starts a pass with POST /api/pipeline/start and no body', () => {
    let done = false;
    service.start().subscribe(() => (done = true));

    const request = http.expectOne({ method: 'POST', url: '/api/pipeline/start' });
    expect(request.request.body).toBeNull();
    request.flush(null, { status: 202, statusText: 'Accepted' });

    expect(done).toBe(true);
  });

  it('reads the status with GET /api/pipeline/status', () => {
    const answer: PipelineStatus = {
      running: true,
      runningSinceUtc: null,
      lastPass: null,
      pollingEnabled: true,
      pollIntervalMinutes: 5,
    };
    let status: PipelineStatus | undefined;
    service.status().subscribe((value) => (status = value));

    http.expectOne({ method: 'GET', url: '/api/pipeline/status' }).flush(answer);

    expect(status).toEqual(answer);
  });
});
