// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { MCP_PLAIN_KEY, mcpKeyCreatedOf, mcpKeyOf, mcpSettingsOf } from '../../testing/mcp.testing';
import { WriteResult } from '../shared/write-result.interface';
import { McpKeyCreateResult } from './mcp-key-create-result.interface';
import { McpSettingsPageService } from './mcp-settings-page.service';

const SETTINGS_URL = '/api/mcp/settings';
const KEYS_URL = '/api/mcp/tokens';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('McpSettingsPageService', () => {
  let http: HttpTestingController;
  let service: McpSettingsPageService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), McpSettingsPageService] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(McpSettingsPageService);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const answerLoad = (settings = mcpSettingsOf(), keys = [mcpKeyOf()]): void => {
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settings);
    http.expectOne({ method: 'GET', url: KEYS_URL }).flush(keys);
  };

  it('loads the switch and the keys together, and keeps the last good ones when a later load fails', () => {
    service.load();
    expect(service.settingsLoading()).toBe(true);
    answerLoad(mcpSettingsOf({ enabled: true }), [mcpKeyOf({ label: 'Claude Code' })]);

    expect(service.settings()).toEqual({ enabled: true, allowedByConfiguration: true, internetMode: false });
    expect(service.keys().map((key) => key.label)).toEqual(['Claude Code']);
    expect(service.settingsErrorKey()).toBeNull();
    expect(service.keysErrorKey()).toBeNull();

    service.load();
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(null, { status: 500, statusText: 'Server Error' });
    http.expectOne({ method: 'GET', url: KEYS_URL }).flush(null, { status: 0, statusText: '' });
    expect(service.settingsErrorKey()).toBe('errors.generic');
    expect(service.keysErrorKey()).toBe('errors.unreachable');
    expect(service.settings()?.enabled).toBe(true);
    expect(service.keys().length).toBe(1);
  });

  it('gives no error text for a 401 on a load: the session interceptor opens the sign-in page', () => {
    service.load();
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });
    http.expectOne({ method: 'GET', url: KEYS_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(service.settingsErrorKey()).toBeNull();
    expect(service.keysErrorKey()).toBeNull();
  });

  it('sets the switch with a PUT and reloads the switch', () => {
    let result: WriteResult | null = null;

    service.setEnabled(true).subscribe((value) => (result = value));
    const put = http.expectOne({ method: 'PUT', url: SETTINGS_URL });
    expect(put.request.body).toEqual({ enabled: true });
    put.flush(null, NO_CONTENT);

    expect(result).toEqual({ errorKey: null, sessionEnded: false });
    http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(mcpSettingsOf({ enabled: true }));
    expect(service.settings()?.enabled).toBe(true);
  });

  it('answers a refused switch (409 DisabledByConfiguration) with its key and reloads nothing', () => {
    let result: WriteResult | null = null;

    service.setEnabled(true).subscribe((value) => (result = value));
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush({ result: 'DisabledByConfiguration' }, { status: 409, statusText: 'Conflict' });

    expect(result).toEqual({ errorKey: 'mcp.error.disabled-by-configuration', sessionEnded: false });
    http.expectNone({ method: 'GET', url: SETTINGS_URL });
  });

  it('tells that the session ended on a 401 of a write', () => {
    let result: WriteResult | null = null;

    service.setEnabled(false).subscribe((value) => (result = value));
    http.expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(result).toEqual({ errorKey: null, sessionEnded: true });
  });

  it('hands the created key to the caller only and keeps it nowhere, also not after the list reloads', () => {
    let result: McpKeyCreateResult | null = null;

    service.createKey({ label: 'Claude Desktop', masking: 'Masked' }).subscribe((value) => (result = value));
    http.expectOne({ method: 'POST', url: KEYS_URL }).flush(mcpKeyCreatedOf(), { status: 201, statusText: 'Created' });

    expect((result as McpKeyCreateResult | null)?.created?.plainKey).toBe(MCP_PLAIN_KEY);
    expect((result as McpKeyCreateResult | null)?.errorKey).toBeNull();
    http.expectOne({ method: 'GET', url: KEYS_URL }).flush([mcpKeyOf(), mcpKeyOf({ id: 'key-2', label: 'Claude Desktop' })]);

    const kept = JSON.stringify([service.settings(), service.keys(), service.keysErrorKey(), service.settingsErrorKey()]);
    expect(kept).not.toContain(MCP_PLAIN_KEY);
    expect(service.keys().map((key) => key.label)).toEqual(['Claude Code', 'Claude Desktop']);
  });

  it.each([
    [409, { result: 'TooManyTokens' }, 'mcp.error.too-many-keys'],
    [400, { result: 'LabelInvalid' }, 'mcp.error.label-invalid'],
    [500, null, 'errors.generic'],
    [0, null, 'errors.unreachable'],
  ])('answers a refused create (%i) with the key %s and no created key, and reloads nothing', (status, body, errorKey) => {
    let result: McpKeyCreateResult | null = null;

    service.createKey({ label: 'x', masking: 'Masked' }).subscribe((value) => (result = value));
    http.expectOne({ method: 'POST', url: KEYS_URL }).flush(body, { status, statusText: 'Refused' });

    expect(result).toEqual({ created: null, errorKey, sessionEnded: false });
    http.expectNone({ method: 'GET', url: KEYS_URL });
  });

  it('sends a create exactly once, never again after a failure', () => {
    service.createKey({ label: 'x', masking: 'Masked' }).subscribe();
    http.expectOne({ method: 'POST', url: KEYS_URL }).flush(null, { status: 500, statusText: 'Server Error' });

    http.expectNone({ method: 'POST', url: KEYS_URL });
  });

  it('revokes a key with a DELETE and reloads the list', () => {
    let result: WriteResult | null = null;

    service.revokeKey('key-1').subscribe((value) => (result = value));
    http.expectOne({ method: 'DELETE', url: '/api/mcp/tokens/key-1' }).flush(null, NO_CONTENT);

    expect(result).toEqual({ errorKey: null, sessionEnded: false });
    http.expectOne({ method: 'GET', url: KEYS_URL }).flush([mcpKeyOf({ state: 'Revoked', revokedUtc: '2026-12-03T11:00:00Z' })]);
    expect(service.keys()[0].state).toBe('Revoked');
  });

  it('says a key is gone on a 404 of a revoke and reloads the list', () => {
    let result: WriteResult | null = null;

    service.revokeKey('key-9').subscribe((value) => (result = value));
    http.expectOne({ method: 'DELETE', url: '/api/mcp/tokens/key-9' }).flush(null, { status: 404, statusText: 'Not Found' });

    expect(result).toEqual({ errorKey: 'mcp.error.not-found', sessionEnded: false });
    http.expectOne({ method: 'GET', url: KEYS_URL }).flush([]);
  });

  it('gives a refused revoke its key and keeps the list', () => {
    let result: WriteResult | null = null;

    service.revokeKey('key-1').subscribe((value) => (result = value));
    http.expectOne({ method: 'DELETE', url: '/api/mcp/tokens/key-1' }).flush(null, { status: 500, statusText: 'Server Error' });

    expect(result).toEqual({ errorKey: 'errors.generic', sessionEnded: false });
    http.expectNone({ method: 'GET', url: KEYS_URL });
  });
});
