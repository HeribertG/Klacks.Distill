// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { SetupPlaybookRun } from '../../domain/models/setup-playbook/setup-playbook-run.interface';
import { setupPlaybookRunOf } from '../../testing/setup-playbook.testing';
import { DataSetupPlaybookService } from './data-setup-playbook.service';

const RUN = setupPlaybookRunOf();
const NO_CONTENT = 204;

describe('DataSetupPlaybookService', () => {
  let http: HttpTestingController;
  let service: DataSetupPlaybookService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(DataSetupPlaybookService);
  });

  afterEach(() => http.verify());

  it('starts a run for a kind in a language', () => {
    let seen: SetupPlaybookRun | undefined;
    service.start('Imap', 'de').subscribe((value) => (seen = value));

    const request = http.expectOne('/api/setup-playbook/run?language=de');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ kind: 'Imap' });
    request.flush(RUN);

    expect(seen).toEqual(RUN);
  });

  it('reads the run in a language', () => {
    let seen: SetupPlaybookRun | null | undefined;
    service.run('it').subscribe((value) => (seen = value));

    const request = http.expectOne('/api/setup-playbook/run?language=it');
    expect(request.request.method).toBe('GET');
    request.flush(RUN);

    expect(seen).toEqual(RUN);
  });

  it('maps the empty answer of a read to null', () => {
    let seen: SetupPlaybookRun | null | undefined;
    service.run('fr').subscribe((value) => (seen = value));

    http.expectOne('/api/setup-playbook/run?language=fr').flush(null, { status: NO_CONTENT, statusText: 'No Content' });

    expect(seen).toBeNull();
  });

  it('ends the run', () => {
    service.end().subscribe();

    const request = http.expectOne('/api/setup-playbook/run');
    expect(request.request.method).toBe('DELETE');
    request.flush(null);
  });

  it('picks a provider playbook by its key', () => {
    service.pick('mail-hostpoint').subscribe();

    const request = http.expectOne('/api/setup-playbook/run/provider');
    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ key: 'mail-hostpoint' });
    request.flush(null);
  });
});
