// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SignalHelperInstallService } from './signal-helper-install.service';

const INSTALL_URL = '/api/linked-device-helpers/signal/install';

describe('SignalHelperInstallService', () => {
  let http: HttpTestingController;
  let service: SignalHelperInstallService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(SignalHelperInstallService);
  });

  afterEach(() => http.verify());

  it('installs once at a time, shows progress and counts a success', () => {
    service.install();
    service.install();
    const request = http.expectOne({ method: 'POST', url: INSTALL_URL });

    expect(request.request.body).toBeNull();
    expect(service.installing()).toBe(true);
    expect(service.resultKey()).toBeNull();

    request.flush({ outcome: 'Installed' });

    expect(service.installing()).toBe(false);
    expect(service.succeeded()).toBe(true);
    expect(service.resultKey()).toBe('linked-device.signal-helper.outcome.installed');
    expect(service.installs()).toBe(1);
  });

  it.each([
    ['NotPublished', 'linked-device.signal-helper.outcome.not-published'],
    ['DownloadFailed', 'linked-device.signal-helper.outcome.download-failed'],
    ['CheckFailed', 'linked-device.signal-helper.outcome.check-failed'],
    ['Unsupported', 'linked-device.signal-helper.outcome.unsupported'],
    ['CustomPath', 'linked-device.signal-helper.outcome.custom-path'],
    ['WriteFailed', 'linked-device.signal-helper.outcome.write-failed'],
    ['Surprise', 'linked-device.signal-helper.outcome.unknown'],
  ])('says %s in plain words and counts no success', (outcome, key) => {
    service.install();
    http.expectOne(INSTALL_URL).flush({ outcome });

    expect(service.resultKey()).toBe(key);
    expect(service.succeeded()).toBe(false);
    expect(service.installs()).toBe(0);
  });

  it('forgets the last result on reset, but not while an install runs', () => {
    service.install();
    service.reset();
    expect(service.installing()).toBe(true);
    http.expectOne(INSTALL_URL).flush({ outcome: 'Installed' });

    service.reset();

    expect(service.resultKey()).toBeNull();
    expect(service.succeeded()).toBe(false);
  });

  it('names an install that runs already (409) and stays silent for 401', () => {
    service.install();
    http.expectOne(INSTALL_URL).flush({ outcome: 'Busy' }, { status: 409, statusText: 'Conflict' });
    expect(service.resultKey()).toBe('linked-device.signal-helper.outcome.busy');

    service.install();
    http.expectOne(INSTALL_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
    expect(service.resultKey()).toBeNull();
    expect(service.installing()).toBe(false);
  });
});
