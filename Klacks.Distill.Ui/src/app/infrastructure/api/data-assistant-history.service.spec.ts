// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AssistantHistoryItem } from '../../domain/models/assistant/assistant-history-item.interface';
import { DataAssistantHistoryService } from './data-assistant-history.service';

describe('DataAssistantHistoryService', () => {
  let http: HttpTestingController;
  let service: DataAssistantHistoryService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(DataAssistantHistoryService);
  });

  afterEach(() => http.verify());

  it('reads the thread with GET', () => {
    const items: AssistantHistoryItem[] = [{ id: 'a', role: 'User', content: 'Hi', createdUtc: '2026-12-02T08:00:00Z' }];
    let result: AssistantHistoryItem[] = [];
    service.list().subscribe((value) => (result = value));

    http.expectOne({ method: 'GET', url: '/api/assistant/history' }).flush(items);

    expect(result).toEqual(items);
  });

  it('deletes the whole thread with DELETE', () => {
    let done = false;
    service.clear().subscribe(() => (done = true));

    http.expectOne({ method: 'DELETE', url: '/api/assistant/history' }).flush(null, { status: 204, statusText: 'No Content' });

    expect(done).toBe(true);
  });
});
