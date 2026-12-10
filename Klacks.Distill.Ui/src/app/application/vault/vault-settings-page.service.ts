// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Channel vault" of the settings page: the overview (status and paired browsers) and the actions on it. A
 * failed load becomes an i18n key, a 401 gives none (the sign-in page takes over); the last good overview stays. downloadExtension
 * hands the packed extension to the caller; a 404 says this installation has none. createPairingCode
 * hands the created code to the caller and keeps nothing of it. revokeDevice and deleteVault return the i18n key of a refusal or that
 * the session ended; whatever worked reloads the overview, and a revoke that found no such browser reloads it too. refresh reads the
 * overview again quietly (no loading state, a failure shows no error), for a poll or a window that got the focus back. Provided by
 * the card, so the data ends with it.
 * @param overview - The overview; null before the first answer
 */
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { vaultErrorKey } from '../../domain/helpers/vault-error-key.helper';
import { VaultOverview } from '../../domain/models/vault/vault-overview.interface';
import { DataVaultService } from '../../infrastructure/api/data-vault.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { WriteResult } from '../shared/write-result.interface';
import { VaultErrorKeys } from '../../domain/constants/vault-error-keys.constants';
import { VaultExtensionDownloadResult } from './vault-extension-download-result.interface';
import { VaultPairingCodeResult } from './vault-pairing-code-result.interface';

const WRITTEN: WriteResult = { errorKey: null, sessionEnded: false };

@Injectable()
export class VaultSettingsPageService {
  private readonly api = inject(DataVaultService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly overviewResource = new LoadedResource<VaultOverview | null>(() => this.api.overview(), null, this.destroyRef);

  readonly overview = this.overviewResource.value;
  readonly loading = this.overviewResource.loading;
  readonly errorKey = this.overviewResource.errorKey;
  readonly answered = this.overviewResource.answered;

  load(): void {
    this.overviewResource.load();
  }

  refresh(): void {
    this.overviewResource.refresh();
  }

  downloadExtension(): Observable<VaultExtensionDownloadResult> {
    return this.api.downloadExtension().pipe(
      map((file): VaultExtensionDownloadResult => ({ file, errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        if (statusOf(error) === HttpStatus.NOT_FOUND) {
          return of<VaultExtensionDownloadResult>({ file: null, errorKey: VaultErrorKeys.EXTENSION_MISSING, sessionEnded: false });
        }
        const refusal = this.refused(error);
        return of<VaultExtensionDownloadResult>({ file: null, errorKey: refusal.errorKey, sessionEnded: refusal.sessionEnded });
      }),
    );
  }

  createPairingCode(): Observable<VaultPairingCodeResult> {
    return this.api.createPairingCode().pipe(
      map((code): VaultPairingCodeResult => ({ code, errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const refusal = this.refused(error);
        return of<VaultPairingCodeResult>({ code: null, errorKey: refusal.errorKey, sessionEnded: refusal.sessionEnded });
      }),
    );
  }

  revokeDevice(id: string): Observable<WriteResult> {
    return this.api.revokeDevice(id).pipe(
      tap(() => this.overviewResource.load()),
      map((): WriteResult => WRITTEN),
      catchError((error: unknown) => {
        if (statusOf(error) === HttpStatus.NOT_FOUND) this.overviewResource.load();
        return of(this.refused(error));
      }),
    );
  }

  deleteVault(): Observable<WriteResult> {
    return this.api.deleteVault().pipe(
      tap(() => this.overviewResource.load()),
      map((): WriteResult => WRITTEN),
      catchError((error: unknown) => of(this.refused(error))),
    );
  }

  private refused(error: unknown): WriteResult {
    const status = statusOf(error);
    return { errorKey: vaultErrorKey(status), sessionEnded: status === HttpStatus.UNAUTHORIZED };
  }
}
