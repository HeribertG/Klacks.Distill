// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { ModelSyncLogEntry } from '../../../../domain/models/llm/model-sync-log-entry.interface';
import { ModelTestResult } from '../../../../domain/models/llm/model-test-result.interface';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { SyncLogCardComponent } from './sync-log-card.component';

const LOG_URL = '/api/llm/models/sync-log?limit=20';

const testOf = (overrides: Partial<ModelTestResult> = {}): ModelTestResult => ({
  apiModelId: 'llama-3',
  modelName: 'Llama 3',
  passed: true,
  errorKind: null,
  durationMs: 1200,
  ...overrides,
});

const entryOf = (overrides: Partial<ModelSyncLogEntry> = {}): ModelSyncLogEntry => ({
  id: 'row-1',
  providerId: 'groq',
  providerName: 'Groq',
  syncedAt: '2026-11-29T10:00:00Z',
  newModelsCount: 2,
  failedModelsCount: 1,
  deactivatedModelsCount: 3,
  newModelNames: ['Llama 3', 'Mixtral'],
  failedModelNames: ['Broken'],
  deactivatedModelNames: ['Old A', 'Old B', 'Old C'],
  modelTestResults: [testOf(), testOf({ apiModelId: 'mixtral', modelName: 'Mixtral' }), testOf({ apiModelId: 'broken', modelName: 'Broken', passed: false, errorKind: 'Timeout', durationMs: 15000 })],
  ...overrides,
});

describe('SyncLogCardComponent', () => {
  let fixture: ComponentFixture<SyncLogCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let page: AiSettingsPageService;

  const open = async (rows: readonly ModelSyncLogEntry[] | 'fail' | 'pending'): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SyncLogCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), AiSettingsPageService, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    page = TestBed.inject(AiSettingsPageService);
    page.loadSyncLog();
    fixture = TestBed.createComponent(SyncLogCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    if (rows === 'pending') return;
    const request = http.expectOne(LOG_URL);
    if (rows === 'fail') {
      request.flush(null, { status: 500, statusText: 'Server Error' });
    } else {
      request.flush(rows);
    }
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.log-row'));
  const toggleOf = (row: HTMLElement): HTMLButtonElement => row.querySelector('button.row-toggle') as HTMLButtonElement;
  const detailOf = (row: HTMLElement): HTMLElement => row.querySelector('.detail') as HTMLElement;
  const expand = async (row: HTMLElement): Promise<void> => {
    toggleOf(row).click();
    await settle(fixture);
  };

  afterEach(() => http.verify());

  describe('the card', () => {
    it('is titled and says what a row is, how many are kept and that only models the update created are switched off', async () => {
      await open([]);

      expect(textOf(host.querySelector('h3'))).toBe('Model update');
      const hint = textOf(host.querySelector('#sync-log-hint'));
      expect(hint).toContain('One row per provider and update that changed something.');
      expect(hint).toContain('This list shows the newest 20 rows; Distill keeps the newest 200.');
      expect(hint).toContain('only switches off models that it created itself');
      expect(hint).not.toMatch(/note/i);
    });

    it('says that no update has changed anything yet when the log is empty', async () => {
      await open([]);

      expect(textOf(host.querySelector('.empty'))).toBe('No update has changed anything yet.');
      expect(rows().length).toBe(0);
    });

    it('says "Loading" and no empty text while the log loads', async () => {
      await open('pending');

      expect(textOf(host.querySelector('[role="status"]'))).toBe('Loading …');
      expect(host.querySelector('.empty')).toBeNull();
      http.expectOne(LOG_URL).flush([]);
    });

    it('shows its own error text with a command to load again when the log fails to load', async () => {
      await open('fail');

      expect(textOf(host.querySelector('[role="alert"]'))).toContain('The list of updates could not be loaded.');
      expect(host.querySelector('.empty')).toBeNull();

      (host.querySelector('button.reload-button') as HTMLButtonElement).click();
      await settle(fixture);
      http.expectOne(LOG_URL).flush([entryOf()]);
      await settle(fixture);

      expect(host.querySelector('[role="alert"]')).toBeNull();
      expect(rows().length).toBe(1);
    });

    it('keeps the rows it has and shows the error when a later load fails', async () => {
      await open([entryOf()]);
      page.loadSyncLog();
      http.expectOne(LOG_URL).flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(rows().length).toBe(1);
      expect(host.querySelector('[role="alert"]')).not.toBeNull();
    });

    it('loads the log again after a model update', async () => {
      await open([entryOf()]);
      page.syncModels().subscribe();
      http.expectOne({ method: 'POST', url: '/api/llm/models/sync' }).flush({ syncedAt: '2026-11-29T11:00:00Z', providers: [] });
      http.expectOne('/api/llm/models').flush([]);
      http.expectOne(LOG_URL).flush([entryOf({ id: 'row-2', providerName: 'Newer' }), entryOf()]);
      await settle(fixture);

      expect(rows().map((row) => textOf(row.querySelector('.provider-name')))).toEqual(['Newer', 'Groq']);
    });
  });

  describe('a row', () => {
    it('shows the time, the provider and the three counts, newest first as the API sends them', async () => {
      await open([entryOf(), entryOf({ id: 'row-2', providerName: 'Second' })]);

      expect(rows().length).toBe(2);
      expect(textOf(rows()[0].querySelector('.when'))).toContain('2026');
      expect(textOf(rows()[0].querySelector('.provider-name'))).toBe('Groq');
      expect(textOf(rows()[1].querySelector('.provider-name'))).toBe('Second');
    });

    it('gives each count an icon, the number and a text for the tooltip and the screen reader, never colour alone', async () => {
      await open([entryOf()]);

      const count = (name: string): HTMLElement => rows()[0].querySelector(`.${name}`) as HTMLElement;
      for (const [name, number, text] of [
        ['count-new', '2', 'New models switched on: 2'],
        ['count-failed', '1', 'New but switched off (test failed): 1'],
        ['count-removed', '3', 'Switched off: 3'],
      ]) {
        expect(count(name).getAttribute('title')).toBe(text);
        expect(count(name).querySelector('fa-icon')?.getAttribute('aria-hidden')).toBe('true');
        expect(count(name).querySelector('svg')).not.toBeNull();
        expect(textOf(count(name).querySelector('span[aria-hidden="true"]'))).toBe(number);
        expect(textOf(count(name).querySelector('.visually-hidden'))).toBe(text);
      }
    });

    it('shows a count of zero as a number, not as nothing', async () => {
      await open([entryOf({ failedModelsCount: 0, failedModelNames: [] })]);

      expect(rows()[0].querySelector('.count-failed')?.getAttribute('title')).toBe('New but switched off (test failed): 0');
    });
  });

  describe('opening a row', () => {
    it('is a real button with aria-expanded and aria-controls, closed at first, and its detail is hidden', async () => {
      await open([entryOf()]);

      const toggle = toggleOf(rows()[0]);
      expect(toggle.tagName).toBe('BUTTON');
      expect(toggle.type).toBe('button');
      expect(toggle.getAttribute('aria-expanded')).toBe('false');
      const controls = toggle.getAttribute('aria-controls') as string;
      expect(host.querySelector(`#${controls}`)).toBe(detailOf(rows()[0]));
      expect(detailOf(rows()[0]).hidden).toBe(true);
    });

    it('opens and closes the detail with the button and keeps aria-expanded in step', async () => {
      await open([entryOf()]);

      await expand(rows()[0]);
      expect(toggleOf(rows()[0]).getAttribute('aria-expanded')).toBe('true');
      expect(detailOf(rows()[0]).hidden).toBe(false);

      await expand(rows()[0]);
      expect(toggleOf(rows()[0]).getAttribute('aria-expanded')).toBe('false');
      expect(detailOf(rows()[0]).hidden).toBe(true);
    });

    it('opens one row without the others, and gives every row its own detail id', async () => {
      await open([entryOf(), entryOf({ id: 'row-2' })]);

      await expand(rows()[1]);

      expect(toggleOf(rows()[0]).getAttribute('aria-expanded')).toBe('false');
      expect(toggleOf(rows()[1]).getAttribute('aria-expanded')).toBe('true');
      expect(detailOf(rows()[0]).id).not.toBe(detailOf(rows()[1]).id);
    });

    it('keeps a row open when the log is loaded again', async () => {
      await open([entryOf()]);
      await expand(rows()[0]);

      page.loadSyncLog();
      http.expectOne(LOG_URL).flush([entryOf()]);
      await settle(fixture);

      expect(toggleOf(rows()[0]).getAttribute('aria-expanded')).toBe('true');
    });
  });

  describe('the detail', () => {
    const names = (kind: string): string[] => Array.from(detailOf(rows()[0]).querySelectorAll(`.names-${kind} li`)).map((item) => textOf(item));

    it('lists the names of the three counts under their own headings', async () => {
      await open([entryOf()]);

      expect(names('new')).toEqual(['Llama 3', 'Mixtral']);
      expect(names('failed')).toEqual(['Broken']);
      expect(names('removed')).toEqual(['Old A', 'Old B', 'Old C']);
      const headings = Array.from(detailOf(rows()[0]).querySelectorAll('h4')).map((heading) => textOf(heading));
      expect(headings).toEqual([
        'Newly switched on',
        'New but switched off (test failed)',
        'Switched off (no longer listed by the provider)',
        'Test calls',
      ]);
    });

    it('leaves out the heading of an empty list', async () => {
      await open([entryOf({ failedModelNames: [], deactivatedModelNames: [], modelTestResults: [] })]);

      expect(Array.from(detailOf(rows()[0]).querySelectorAll('h4')).map((heading) => textOf(heading))).toEqual(['Newly switched on']);
    });

    it('shows passed and failed tests with an icon and in words, with the name, the id at the provider and the time', async () => {
      await open([entryOf()]);

      const tests = Array.from(detailOf(rows()[0]).querySelectorAll('li.test'));
      expect(tests.length).toBe(3);
      expect(textOf(tests[0].querySelector('.test-name'))).toBe('Llama 3');
      expect(textOf(tests[0].querySelector('.api-id'))).toBe('llama-3');
      expect(textOf(tests[0].querySelector('.test-result'))).toMatch(/^Test passed · 1\.2\s?sec$/);
      expect(tests[0].classList.contains('is-failed')).toBe(false);
      expect(tests[0].querySelector('fa-icon')?.getAttribute('aria-hidden')).toBe('true');
      expect(textOf(tests[2].querySelector('.test-result'))).toMatch(/^Test failed · timed out · 15\s?sec$/);
      expect(tests[2].classList.contains('is-failed')).toBe(true);
      expect(tests[0].querySelector('svg')?.getAttribute('data-icon')).toBe('circle-check');
      expect(tests[2].querySelector('svg')?.getAttribute('data-icon')).toBe('circle-xmark');
    });

    it.each([
      ['Timeout', 'timed out'],
      ['Unauthorized', 'not allowed (key?)'],
      ['RateLimited', 'too many requests'],
      ['BadAnswer', 'unreadable answer'],
      ['Unreachable', 'not reachable'],
      ['DestinationNotApproved', 'private address not approved'],
      ['Other', 'other error'],
      ['SomethingNew', 'unknown error'],
      ['constructor', 'unknown error'],
    ])('says the failure category %s in plain words as "%s"', async (errorKind, text) => {
      await open([entryOf({ modelTestResults: [testOf({ passed: false, errorKind, durationMs: 40 })] })]);

      expect(textOf(detailOf(rows()[0]).querySelector('.test-result'))).toMatch(new RegExp(`^Test failed · ${text.replace(/[()?]/g, '\\$&')} · 40\\s?ms$`));
    });

    it('shows a time below a second in milliseconds and a longer one in seconds', async () => {
      await open([entryOf({ modelTestResults: [testOf({ durationMs: 350 }), testOf({ durationMs: 2540 })] })]);

      const results = Array.from(detailOf(rows()[0]).querySelectorAll('.test-result')).map((item) => textOf(item));
      expect(results[0]).toMatch(/350\s?ms$/);
      expect(results[1]).toMatch(/2\.5\s?sec$/);
    });
  });
});
