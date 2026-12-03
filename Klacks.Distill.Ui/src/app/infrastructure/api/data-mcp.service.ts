// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the routes for external AI tools (MCP): the main switch (read and set) and the keys (list, create, revoke). The
 * guard header comes from the interceptor. Nothing is repeated: a refused write fails the same way again, and a repeated create
 * would issue a second key. The key is only in the answer of the create call; it is never sent in an address.
 * @param enabled - The new state of the main switch
 * @param request - Label and masking of the new key
 * @param id - The id of the key to revoke
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiRoutes, mcpKeyUrl } from '../../domain/constants/api-routes.constants';
import { CreateMcpKeyRequest } from '../../domain/models/mcp/create-mcp-key-request.interface';
import { McpKeyCreated } from '../../domain/models/mcp/mcp-key-created.interface';
import { McpKeySummary } from '../../domain/models/mcp/mcp-key-summary.interface';
import { McpSettings } from '../../domain/models/mcp/mcp-settings.interface';

@Injectable({ providedIn: 'root' })
export class DataMcpService {
  private readonly http = inject(HttpClient);

  settings(): Observable<McpSettings> {
    return this.http.get<McpSettings>(ApiRoutes.MCP_SETTINGS);
  }

  updateSettings(enabled: boolean): Observable<void> {
    return this.http.put<void>(ApiRoutes.MCP_SETTINGS, { enabled });
  }

  keys(): Observable<McpKeySummary[]> {
    return this.http.get<McpKeySummary[]>(ApiRoutes.MCP_KEYS);
  }

  createKey(request: CreateMcpKeyRequest): Observable<McpKeyCreated> {
    return this.http.post<McpKeyCreated>(ApiRoutes.MCP_KEYS, { label: request.label, masking: request.masking });
  }

  revokeKey(id: string): Observable<void> {
    return this.http.delete<void>(mcpKeyUrl(id));
  }
}
