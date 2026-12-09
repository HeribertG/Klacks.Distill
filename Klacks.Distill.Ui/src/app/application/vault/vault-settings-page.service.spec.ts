// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { VAULT_PAIRING_CODE, emptyVaultOverview, vaultDeviceOf, vaultOverviewOf, vaultPairingCodeOf } from '../../testing/vault.testing';
import { WriteResult } from '../shared/write-result.interface';
import { VaultExtensionDownloadResult } from './vault-extension-download-result.interface';
import { VaultPairingCodeResult } from './vault-pairing-code-result.interface';
import { VaultSettingsPageService } from './vault-settings-page.service';

const VAULT_URL = '/api/vault';
const PAIRING_CODE_URL = '/api/vault/pairing-code';
const DEVICE_URL = '/api/vault/devices/device-1';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const EXTENSION_URL = '/api/vault/extension';

describe('VaultSettingsPageService', () => {
  let http: HttpTestingController;
  let service: VaultSettingsPageService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), VaultSettingsPageService] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(VaultSettingsPageService);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  it('loads the overview and keeps the last good one when a later load fails', () => {
    service.load();
    expect(service.loading()).toBe(true);
    http.expectOne({ method: 'GET', url: VAULT_URL }).flush(vaultOverviewOf());

    expect(service.overview()?.entryCount).toBe(3);
    expect(service.answered()).toBe(true);
    expect(service.errorKey()).toBeNull();

    service.load();
    http.expectOne({ method: 'GET', url: VAULT_URL }).flush(null, { status: 500, statusText: 'Server Error' });
    expect(service.errorKey()).toBe('errors.generic');
    expect(service.overview()?.entryCount).toBe(3);
  });

  it('gives no error text for a 401 on a load: the session interceptor opens the sign-in page', () => {
    service.load();
    http.expectOne({ method: 'GET', url: VAULT_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(service.errorKey()).toBeNull();
  });

  it('hands the created code to the caller only and keeps it nowhere, also not after a reload', () => {
    let result: VaultPairingCodeResult | null = null;

    service.createPairingCode().subscribe((value) => (result = value));
    http.expectOne({ method: 'POST', url: PAIRING_CODE_URL }).flush(vaultPairingCodeOf(), { status: 201, statusText: 'Created' });

    expect((result as VaultPairingCodeResult | null)?.code?.code).toBe(VAULT_PAIRING_CODE);
    expect((result as VaultPairingCodeResult | null)?.errorKey).toBeNull();
    service.load();
    http.expectOne({ method: 'GET', url: VAULT_URL }).flush(emptyVaultOverview());

    const kept = JSON.stringify([service.overview(), service.errorKey(), service.loading(), service.answered()]);
    expect(kept).not.toContain(VAULT_PAIRING_CODE);
  });

  it.each([
    [400, 'vault.error.invalid'],
    [403, 'errors.generic'],
    [500, 'errors.generic'],
    [0, 'errors.unreachable'],
  ])('answers a refused pairing code (%i) with the key %s and no code, and sends it exactly once', (status, errorKey) => {
    let result: VaultPairingCodeResult | null = null;

    service.createPairingCode().subscribe((value) => (result = value));
    http.expectOne({ method: 'POST', url: PAIRING_CODE_URL }).flush(null, { status, statusText: 'Refused' });

    expect(result).toEqual({ code: null, errorKey, sessionEnded: false });
    http.expectNone({ method: 'POST', url: PAIRING_CODE_URL });
    http.expectNone({ method: 'GET', url: VAULT_URL });
  });

  it('tells that the session ended on a 401 of a pairing code', () => {
    let result: VaultPairingCodeResult | null = null;

    service.createPairingCode().subscribe((value) => (result = value));
    http.expectOne({ method: 'POST', url: PAIRING_CODE_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(result).toEqual({ code: null, errorKey: null, sessionEnded: true });
  });

  it('revokes a browser with a DELETE and reloads the overview', () => {
    let result: WriteResult | null = null;

    service.revokeDevice('device-1').subscribe((value) => (result = value));
    http.expectOne({ method: 'DELETE', url: DEVICE_URL }).flush(null, NO_CONTENT);

    expect(result).toEqual({ errorKey: null, sessionEnded: false });
    http.expectOne({ method: 'GET', url: VAULT_URL }).flush(vaultOverviewOf({ devices: [vaultDeviceOf({ revokedUtc: '2026-12-08T11:00:00Z' })] }));
    expect(service.overview()?.devices[0].revokedUtc).toBe('2026-12-08T11:00:00Z');
  });

  it('says a browser is gone on a 404 of a revoke and reloads the overview', () => {
    let result: WriteResult | null = null;

    service.revokeDevice('device-1').subscribe((value) => (result = value));
    http.expectOne({ method: 'DELETE', url: DEVICE_URL }).flush(null, { status: 404, statusText: 'Not Found' });

    expect(result).toEqual({ errorKey: 'vault.error.not-found', sessionEnded: false });
    http.expectOne({ method: 'GET', url: VAULT_URL }).flush(vaultOverviewOf({ devices: [] }));
    expect(service.overview()?.devices).toEqual([]);
  });

  it('gives a refused revoke its key and keeps the overview', () => {
    let result: WriteResult | null = null;

    service.revokeDevice('device-1').subscribe((value) => (result = value));
    http.expectOne({ method: 'DELETE', url: DEVICE_URL }).flush(null, { status: 500, statusText: 'Server Error' });

    expect(result).toEqual({ errorKey: 'errors.generic', sessionEnded: false });
    http.expectNone({ method: 'GET', url: VAULT_URL });
  });

  it('deletes the vault with a DELETE and reloads the overview', () => {
    let result: WriteResult | null = null;

    service.deleteVault().subscribe((value) => (result = value));
    http.expectOne({ method: 'DELETE', url: VAULT_URL }).flush(null, NO_CONTENT);

    expect(result).toEqual({ errorKey: null, sessionEnded: false });
    http.expectOne({ method: 'GET', url: VAULT_URL }).flush(emptyVaultOverview());
    expect(service.overview()?.initialized).toBe(false);
  });

  it('gives a refused deletion its key, reloads nothing, and tells that the session ended on a 401', () => {
    let refused: WriteResult | null = null;
    let ended: WriteResult | null = null;

    service.deleteVault().subscribe((value) => (refused = value));
    http.expectOne({ method: 'DELETE', url: VAULT_URL }).flush(null, { status: 500, statusText: 'Server Error' });
    service.deleteVault().subscribe((value) => (ended = value));
    http.expectOne({ method: 'DELETE', url: VAULT_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(refused).toEqual({ errorKey: 'errors.generic', sessionEnded: false });
    expect(ended).toEqual({ errorKey: null, sessionEnded: true });
    http.expectNone({ method: 'GET', url: VAULT_URL });
  });

  it('downloads the packed extension as a blob', () => {
    let result: VaultExtensionDownloadResult | null = null;
    const zip = new Blob(['PK'], { type: 'application/zip' });

    service.downloadExtension().subscribe((value) => (result = value));
    http.expectOne({ method: 'GET', url: EXTENSION_URL }).flush(zip);

    expect((result as VaultExtensionDownloadResult | null)?.file).toBeInstanceOf(Blob);
    expect((result as VaultExtensionDownloadResult | null)?.errorKey).toBeNull();
  });

  it('says that this installation has no packed extension on a 404, and that the session ended on a 401', () => {
    let missing: VaultExtensionDownloadResult | null = null;
    let ended: VaultExtensionDownloadResult | null = null;

    service.downloadExtension().subscribe((value) => (missing = value));
    http.expectOne({ method: 'GET', url: EXTENSION_URL }).flush(new Blob(), { status: 404, statusText: 'Not Found' });
    service.downloadExtension().subscribe((value) => (ended = value));
    http.expectOne({ method: 'GET', url: EXTENSION_URL }).flush(new Blob(), { status: 401, statusText: 'Unauthorized' });

    expect(missing).toEqual({ file: null, errorKey: 'vault.download.missing', sessionEnded: false });
    expect(ended).toEqual({ file: null, errorKey: null, sessionEnded: true });
  });
});
