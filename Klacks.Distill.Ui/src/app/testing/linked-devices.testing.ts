// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Helpers for specs that show the card "Konten": entries of the helper list and an answer to the open helper and session reads,
 * so a spec that is not about WhatsApp or Signal can verify that no other request is open.
 * @param network - WhatsApp or Signal
 * @param change - The fields that differ from the default entry
 * @param http - The testing backend of the spec
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ApiRoutes } from '../domain/constants/api-routes.constants';
import { LinkedDeviceHelperInfo } from '../domain/models/linked-devices/linked-device-helper-info.interface';
import { LinkedDeviceNetwork } from '../domain/models/linked-devices/linked-device-network.type';

export const helperOf = (network: LinkedDeviceNetwork, change: Partial<LinkedDeviceHelperInfo> = {}): LinkedDeviceHelperInfo => ({
  network,
  available: true,
  reason: null,
  helperVersion: '1.0.0',
  builtUtc: '2026-11-30T10:00:00Z',
  ageDays: 3,
  ageWarning: false,
  installable: false,
  updateAvailable: false,
  ...change,
});

export const NO_HELPERS: readonly LinkedDeviceHelperInfo[] = [
  helperOf('WhatsApp', { available: false, reason: 'NotConfigured', helperVersion: null, builtUtc: null, ageDays: null }),
  helperOf('Signal', { available: false, reason: 'NotConfigured', helperVersion: null, builtUtc: null, ageDays: null }),
];

export const answerLinkedDeviceReads = (http: HttpTestingController, helpers: readonly LinkedDeviceHelperInfo[] = NO_HELPERS): void => {
  http.match({ method: 'GET', url: ApiRoutes.LINKED_DEVICE_HELPERS }).filter((request) => !request.cancelled).forEach((request) => request.flush(helpers));
  http.match({ method: 'GET', url: ApiRoutes.LINKED_DEVICE_SESSIONS }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
};
