// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { VAULT_PAIRING_CODE, vaultOverviewOf, vaultPairingCodeOf } from '../../testing/vault.testing';
import { VaultOverview } from '../../domain/models/vault/vault-overview.interface';
import { VaultPairingCode } from '../../domain/models/vault/vault-pairing-code.interface';
import { distillRequestInterceptor } from '../http/distill-request.interceptor';
import { DataVaultService } from './data-vault.service';

const VAULT_URL = '/api/vault';
const PAIRING_CODE_URL = '/api/vault/pairing-code';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('DataVaultService', () => {
  let api: DataVaultService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([distillRequestInterceptor])), provideHttpClientTesting()] });
    api = TestBed.inject(DataVaultService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the overview with a GET', () => {
    let overview: VaultOverview | null = null;

    api.overview().subscribe((value) => (overview = value));
    const request = http.expectOne(VAULT_URL);
    request.flush(vaultOverviewOf());

    expect(request.request.method).toBe('GET');
    expect(overview).toEqual(vaultOverviewOf());
  });

  it('creates a pairing code with a POST without a body and with the guard header', () => {
    let created: VaultPairingCode | null = null;

    api.createPairingCode().subscribe((value) => (created = value));
    const request = http.expectOne(PAIRING_CODE_URL);
    request.flush(vaultPairingCodeOf(), { status: 201, statusText: 'Created' });

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toBeNull();
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
    expect(created).toEqual(vaultPairingCodeOf());
  });

  it('revokes a browser with a DELETE on its id, encoded, without a body', () => {
    api.revokeDevice('a/b c').subscribe();

    const request = http.expectOne('/api/vault/devices/a%2Fb%20c');
    request.flush(null, NO_CONTENT);

    expect(request.request.method).toBe('DELETE');
    expect(request.request.body).toBeNull();
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
  });

  it('deletes the vault with a DELETE on the vault itself, without a body', () => {
    api.deleteVault().subscribe();

    const request = http.expectOne(VAULT_URL);
    request.flush(null, NO_CONTENT);

    expect(request.request.method).toBe('DELETE');
    expect(request.request.body).toBeNull();
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
  });

  it('sends a created code nowhere: the requests that follow its answer carry it in no address, body or header', () => {
    let created = '';
    api.createPairingCode().subscribe((answer) => (created = answer.code));
    const creating = http.expectOne({ method: 'POST', url: PAIRING_CODE_URL });
    creating.flush(vaultPairingCodeOf(), { status: 201, statusText: 'Created' });
    expect(created).toBe(VAULT_PAIRING_CODE);

    api.overview().subscribe();
    api.revokeDevice('device-1').subscribe();
    api.deleteVault().subscribe();
    const later = http.match(() => true);

    expect(later.length).toBe(3);
    for (const request of [creating, ...later]) {
      const carried = [request.request.urlWithParams, JSON.stringify(request.request.body), ...request.request.headers.keys().map((name) => request.request.headers.get(name))];
      expect(carried.join(' | ')).not.toContain(VAULT_PAIRING_CODE);
    }
    later.forEach((request) => request.flush(null));
  });
});
