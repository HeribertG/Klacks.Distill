// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "External AI tools (MCP)" of the settings page: the main switch, the list of keys and the actions on them.
 * A failed load becomes an i18n key, a 401 gives none (the sign-in page takes over); the last good value stays. setEnabled and
 * revokeKey return the i18n key of a refusal or that the session ended; whatever worked reloads what it changed. createKey hands the
 * created key, which carries the one-time key, to the caller and keeps nothing of it: the list is reloaded from the API, which
 * never repeats the key. Provided by the card, so the data ends with it.
 * @param settings - The switch; null before the first answer
 * @param keys - The keys of the list (never the key itself)
 */
import { HttpErrorResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { mcpErrorKey } from '../../domain/helpers/mcp-error-key.helper';
import { CreateMcpKeyRequest } from '../../domain/models/mcp/create-mcp-key-request.interface';
import { McpKeySummary } from '../../domain/models/mcp/mcp-key-summary.interface';
import { McpSettings } from '../../domain/models/mcp/mcp-settings.interface';
import { DataMcpService } from '../../infrastructure/api/data-mcp.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { WriteResult } from '../shared/write-result.interface';
import { McpKeyCreateResult } from './mcp-key-create-result.interface';

const WRITTEN: WriteResult = { errorKey: null, sessionEnded: false };

@Injectable()
export class McpSettingsPageService {
  private readonly api = inject(DataMcpService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly settingsResource = new LoadedResource<McpSettings | null>(() => this.api.settings(), null, this.destroyRef);
  private readonly keysResource = new LoadedResource<readonly McpKeySummary[]>(() => this.api.keys(), [], this.destroyRef);

  readonly settings = this.settingsResource.value;
  readonly settingsLoading = this.settingsResource.loading;
  readonly settingsErrorKey = this.settingsResource.errorKey;
  readonly keys = this.keysResource.value;
  readonly keysLoading = this.keysResource.loading;
  readonly keysErrorKey = this.keysResource.errorKey;
  readonly keysAnswered = this.keysResource.answered;

  load(): void {
    this.settingsResource.load();
    this.keysResource.load();
  }

  setEnabled(enabled: boolean): Observable<WriteResult> {
    return this.api.updateSettings(enabled).pipe(
      tap(() => this.settingsResource.load()),
      map((): WriteResult => WRITTEN),
      catchError((error: unknown) => of(this.refused(error))),
    );
  }

  createKey(request: CreateMcpKeyRequest): Observable<McpKeyCreateResult> {
    return this.api.createKey(request).pipe(
      tap(() => this.keysResource.load()),
      map((created): McpKeyCreateResult => ({ created, errorKey: null, sessionEnded: false })),
      catchError((error: unknown) => {
        const refusal = this.refused(error);
        return of<McpKeyCreateResult>({ created: null, errorKey: refusal.errorKey, sessionEnded: refusal.sessionEnded });
      }),
    );
  }

  revokeKey(id: string): Observable<WriteResult> {
    return this.api.revokeKey(id).pipe(
      tap(() => this.keysResource.load()),
      map((): WriteResult => WRITTEN),
      catchError((error: unknown) => {
        if (statusOf(error) === HttpStatus.NOT_FOUND) this.keysResource.load();
        return of(this.refused(error));
      }),
    );
  }

  private refused(error: unknown): WriteResult {
    const status = statusOf(error);
    return {
      errorKey: mcpErrorKey(status, error instanceof HttpErrorResponse ? error.error : null),
      sessionEnded: status === HttpStatus.UNAUTHORIZED,
    };
  }
}
