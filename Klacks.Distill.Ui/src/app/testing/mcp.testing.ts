// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builders of the answers of the routes for external AI tools that the specs flush: the switch, a key of the list and a created key,
 * and the answer to the two reads a settings card opens with.
 */
import { HttpTestingController } from '@angular/common/http/testing';
import { ApiRoutes } from '../domain/constants/api-routes.constants';
import { McpKeyCreated } from '../domain/models/mcp/mcp-key-created.interface';
import { McpKeySummary } from '../domain/models/mcp/mcp-key-summary.interface';
import { McpSettings } from '../domain/models/mcp/mcp-settings.interface';

export const MCP_PLAIN_KEY = 'distill_mcp_Zk3Qp9TgW1vXb7LrN2sYc5HdJ8mAe4UoF6iKt0RaGwE';

export const mcpSettingsOf = (change: Partial<McpSettings> = {}): McpSettings => ({ enabled: false, allowedByConfiguration: true, internetMode: false, ...change });

export const mcpKeyOf = (change: Partial<McpKeySummary> = {}): McpKeySummary => ({
  id: 'key-1',
  label: 'Claude Code',
  displaySuffix: 'wGwE',
  masking: 'Masked',
  accessMode: 'Read',
  state: 'Active',
  createdUtc: '2026-12-01T08:00:00Z',
  lastUsedUtc: '2026-12-03T09:30:00Z',
  expiresUtc: '2027-03-01T08:00:00Z',
  revokedUtc: null,
  callsLast30Days: 12,
  ...change,
});

export const mcpKeyCreatedOf = (change: Partial<McpKeyCreated> = {}): McpKeyCreated => ({
  id: 'key-2',
  label: 'Claude Desktop',
  displaySuffix: MCP_PLAIN_KEY.slice(-4),
  masking: 'Masked',
  accessMode: 'Read',
  createdUtc: '2026-12-03T10:00:00Z',
  expiresUtc: '2027-03-03T10:00:00Z',
  plainKey: MCP_PLAIN_KEY,
  ...change,
});

export const answerMcpReads = (
  http: HttpTestingController,
  settings: McpSettings = mcpSettingsOf(),
  keys: readonly McpKeySummary[] = [],
): void => {
  http.match({ method: 'GET', url: ApiRoutes.MCP_SETTINGS }).filter((request) => !request.cancelled).forEach((request) => request.flush(settings));
  http.match({ method: 'GET', url: ApiRoutes.MCP_KEYS }).filter((request) => !request.cancelled).forEach((request) => request.flush(keys));
};
