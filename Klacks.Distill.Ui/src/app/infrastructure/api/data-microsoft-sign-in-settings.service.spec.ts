// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MicrosoftSignInSettings } from '../../domain/models/microsoft/microsoft-sign-in-settings.interface';
import { DataMicrosoftSignInSettingsService } from './data-microsoft-sign-in-settings.service';

const SETTINGS_URL = '/api/microsoft-sign-in/settings';
const OWN_ID = '22222222-2222-2222-2222-222222222222';

describe('DataMicrosoftSignInSettingsService', () => {
  let http: HttpTestingController;
  let service: DataMicrosoftSignInSettingsService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(DataMicrosoftSignInSettingsService);
  });

  afterEach(() => http.verify());

  it('reads the settings', () => {
    let seen: MicrosoftSignInSettings | undefined;
    service.get().subscribe((value) => (seen = value));
    const request = http.expectOne(SETTINGS_URL);
    expect(request.request.method).toBe('GET');
    request.flush({ ready: true, ownClientId: null });
    expect(seen).toEqual({ ready: true, ownClientId: null });
  });

  it('saves an own id once', () => {
    service.set(OWN_ID).subscribe();
    const request = http.expectOne(SETTINGS_URL);
    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ clientId: OWN_ID });
    request.flush(null);
  });

  it('goes back to the standard', () => {
    service.reset().subscribe();
    const request = http.expectOne(SETTINGS_URL);
    expect(request.request.method).toBe('DELETE');
    request.flush(null);
  });
});
