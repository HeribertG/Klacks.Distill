// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { distillRequestInterceptor } from '../http/distill-request.interceptor';
import { mcpKeyCreatedOf, MCP_PLAIN_KEY } from '../../testing/mcp.testing';
import { DataMcpService } from './data-mcp.service';

const SETTINGS_URL = '/api/mcp/settings';
const KEYS_URL = '/api/mcp/tokens';

describe('DataMcpService', () => {
  let api: DataMcpService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(withInterceptors([distillRequestInterceptor])), provideHttpClientTesting()] });
    api = TestBed.inject(DataMcpService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads the switch and the list of keys with a GET', () => {
    api.settings().subscribe();
    api.keys().subscribe();

    const settings = http.expectOne(SETTINGS_URL);
    const keys = http.expectOne(KEYS_URL);
    expect([settings.request.method, keys.request.method]).toEqual(['GET', 'GET']);
    settings.flush({ enabled: false, allowedByConfiguration: true, internetMode: false });
    keys.flush([]);
  });

  it('sets the switch with a PUT of {enabled} and the guard header', () => {
    api.updateSettings(true).subscribe();

    const request = http.expectOne(SETTINGS_URL);
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('PUT');
    expect(request.request.body).toEqual({ enabled: true });
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
  });

  it('creates a key with a POST of label and masking only (no access mode), and the guard header', () => {
    api.createKey({ label: 'Claude Code', masking: 'Masked' }).subscribe();

    const request = http.expectOne(KEYS_URL);
    request.flush({});

    expect(request.request.method).toBe('POST');
    expect(request.request.body).toEqual({ label: 'Claude Code', masking: 'Masked' });
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
  });

  it('revokes a key with a DELETE on its id, encoded, without a body', () => {
    api.revokeKey('a/b c').subscribe();

    const request = http.expectOne('/api/mcp/tokens/a%2Fb%20c');
    request.flush(null, { status: 204, statusText: 'No Content' });

    expect(request.request.method).toBe('DELETE');
    expect(request.request.body).toBeNull();
    expect(request.request.headers.get('X-Distill-Request')).toBe('1');
  });

  it('sends a created key nowhere: the requests that follow its answer carry it in no address, body or header', () => {
    let created = '';
    api.createKey({ label: 'x', masking: 'Unmasked' }).subscribe((answer) => (created = answer.plainKey));
    const creating = http.expectOne({ method: 'POST', url: KEYS_URL });
    creating.flush(mcpKeyCreatedOf());
    expect(created).toBe(MCP_PLAIN_KEY);

    api.keys().subscribe();
    api.settings().subscribe();
    api.revokeKey(mcpKeyCreatedOf().id).subscribe();
    const later = http.match(() => true);

    expect(later.length).toBe(3);
    for (const request of [creating, ...later]) {
      const carried = [request.request.urlWithParams, JSON.stringify(request.request.body), ...request.request.headers.keys().map((name) => request.request.headers.get(name))];
      expect(carried.join(' | ')).not.toContain(MCP_PLAIN_KEY);
    }
    later.forEach((request) => request.flush(null));
  });
});
