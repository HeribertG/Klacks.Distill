// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builders of the answers of the owner's channel vault routes that the specs flush: the overview, a paired browser and a new pairing
 * code, and the answer to the read a settings card opens with.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ApiRoutes } from '../domain/constants/api-routes.constants';
import { VaultDeviceSummary } from '../domain/models/vault/vault-device-summary.interface';
import { VaultOverview } from '../domain/models/vault/vault-overview.interface';
import { VaultPairingCode } from '../domain/models/vault/vault-pairing-code.interface';

export const VAULT_PAIRING_CODE = 'ABCD-EFGH';

export const vaultDeviceOf = (change: Partial<VaultDeviceSummary> = {}): VaultDeviceSummary => ({
  id: 'device-1',
  name: 'Chrome on the office PC',
  createdUtc: '2026-12-01T08:00:00Z',
  lastUsedUtc: '2026-12-03T09:30:00Z',
  revokedUtc: null,
  ...change,
});

export const vaultOverviewOf = (change: Partial<VaultOverview> = {}): VaultOverview => ({
  initialized: true,
  entryCount: 3,
  devices: [vaultDeviceOf()],
  ...change,
});

export const emptyVaultOverview = (): VaultOverview => vaultOverviewOf({ initialized: false, entryCount: 0, devices: [] });

export const vaultPairingCodeOf = (change: Partial<VaultPairingCode> = {}): VaultPairingCode => ({
  code: VAULT_PAIRING_CODE,
  expiresUtc: '2026-12-08T10:10:00Z',
  ...change,
});

export const answerVaultReads = (http: HttpTestingController, overview: VaultOverview = emptyVaultOverview()): void => {
  http.match({ method: 'GET', url: ApiRoutes.VAULT }).filter((request) => !request.cancelled).forEach((request) => request.flush(overview));
};
