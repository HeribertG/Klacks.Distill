// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the owner's channel vault routes: the overview (status and paired browsers), the packed browser extension (a zip),
 * a new pairing code, disconnecting a browser and deleting the vault. Nothing secret passes here except the pairing code, which is only in the answer of the create call
 * and never in an address. The guard header comes from the interceptor; the fresh sign-in a pairing code or a deletion needs is
 * asked by the fresh-sign-in interceptor. Nothing is repeated: a repeated create would replace the code the owner just saw.
 * @param id - The id of the browser to disconnect
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, vaultDeviceUrl } from '../../domain/constants/api-routes.constants';
import { VaultOverview } from '../../domain/models/vault/vault-overview.interface';
import { VaultPairingCode } from '../../domain/models/vault/vault-pairing-code.interface';

@Injectable({ providedIn: 'root' })
export class DataVaultService {
  private readonly http = inject(HttpClient);

  overview(): Observable<VaultOverview> {
    return this.http.get<VaultOverview>(ApiRoutes.VAULT);
  }

  downloadExtension(): Observable<Blob> {
    return this.http.get(ApiRoutes.VAULT_EXTENSION, { responseType: 'blob' });
  }

  createPairingCode(): Observable<VaultPairingCode> {
    return this.http.post<VaultPairingCode>(ApiRoutes.VAULT_PAIRING_CODE, null);
  }

  revokeDevice(id: string): Observable<void> {
    return this.http.delete<void>(vaultDeviceUrl(id));
  }

  deleteVault(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.VAULT);
  }
}
