// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { ModelSyncProviderResult } from '../../../../../domain/models/llm/model-sync-provider-result.interface';
import { ModelSyncResult } from '../../../../../domain/models/llm/model-sync-result.interface';
import { providerOf, settingsOf } from '../../../../../testing/ai-settings.testing';
import { settle, textOf } from '../../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../../testing/translation.testing';
import { ModelSyncResultDialogComponent } from './model-sync-result-dialog.component';

const lineOf = (overrides: Partial<ModelSyncProviderResult> = {}): ModelSyncProviderResult => ({
  providerId: 'deepseek',
  newModelsCount: 0,
  failedModelsCount: 0,
  deactivatedModelsCount: 0,
  skipped: null,
  listIncomplete: false,
  ...overrides,
});

const resultOf = (providers: readonly ModelSyncProviderResult[]): ModelSyncResult => ({ syncedAt: '2026-11-29T10:00:00Z', providers });

describe('ModelSyncResultDialogComponent', () => {
  let fixture: ComponentFixture<ModelSyncResultDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };

  const open = async (result: ModelSyncResult): Promise<void> => {
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ModelSyncResultDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), AiSettingsPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(AiSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush([providerOf(), providerOf({ providerId: 'groq', providerName: 'Groq' })]);
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/settings').flush(settingsOf());
    fixture = TestBed.createComponent(ModelSyncResultDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentInstance.configure(result);
    await settle(fixture);
  };

  const lines = (): HTMLElement[] => Array.from(host.querySelectorAll('li.provider'));

  afterEach(() => http.verify());

  it('is titled, has one command to close, and sends no request of its own', async () => {
    await open(resultOf([lineOf()]));

    expect(textOf(host.querySelector('#model-sync-title'))).toBe('Result of the model update');
    expect(host.querySelector('.modal-title')?.tagName).toBe('H2');
    expect(host.querySelectorAll('.modal-footer button').length).toBe(1);
    (host.querySelector('#model-sync-close') as HTMLButtonElement).click();
    expect(activeModal.close).toHaveBeenCalledTimes(1);
  });

  it('says when the update ran', async () => {
    await open(resultOf([lineOf()]));

    expect(textOf(host.querySelector('.time'))).toContain('Update of ');
  });

  describe('the counts', () => {
    it('keeps the three counts apart in the summary: new, new but switched off, and switched off, never added together', async () => {
      await open(
        resultOf([
          lineOf({ newModelsCount: 2, failedModelsCount: 1, deactivatedModelsCount: 0 }),
          lineOf({ providerId: 'groq', newModelsCount: 1, failedModelsCount: 4, deactivatedModelsCount: 2 }),
        ]),
      );

      expect(textOf(host.querySelector('#model-sync-summary'))).toBe('New models switched on: 3. New but switched off: 5. Switched off: 2.');
    });

    it('shows the three counts of every provider on its own line, with the name from the list of providers', async () => {
      await open(
        resultOf([
          lineOf({ newModelsCount: 2, failedModelsCount: 1, deactivatedModelsCount: 0 }),
          lineOf({ providerId: 'groq', newModelsCount: 0, failedModelsCount: 0, deactivatedModelsCount: 3 }),
        ]),
      );

      expect(lines().length).toBe(2);
      expect(textOf(lines()[0].querySelector('.name'))).toBe('DeepSeek');
      expect(textOf(lines()[0].querySelector('.counts'))).toBe('Newly switched on: 2, new but switched off: 1, switched off: 0');
      expect(textOf(lines()[1].querySelector('.name'))).toBe('Groq');
      expect(textOf(lines()[1].querySelector('.counts'))).toBe('Newly switched on: 0, new but switched off: 0, switched off: 3');
    });

    it('falls back to the id of a provider that is not in the list', async () => {
      await open(resultOf([lineOf({ providerId: 'gone-ai' })]));

      expect(textOf(lines()[0].querySelector('.name'))).toBe('gone-ai');
    });
  });

  describe('why a provider was skipped', () => {
    it.each([
      ['NoKey', 'Needs a key but has none, or the stored key cannot be read'],
      ['BudgetExhausted', 'Daily budget used up, not tested'],
      ['ProviderError', 'The model list was not usable, or the stored address is not allowed.'],
      ['Unreachable', 'Provider does not answer'],
      [
        'DestinationNotApproved',
        'The provider\'s address is in a private network or on the server itself and is not approved (Settings, section "Accounts", card "Approved private destinations").',
      ],
      ['TestLimitReached', 'Only a few new models per provider are tested in each update; the next update goes on.'],
      ['KeyRejected', "The provider refused the key. Check the key on the provider's website and enter it again."],
      [
        'ChangedDuringSync',
        'The update for this provider was ended because it was changed, deleted or switched off in the meantime. What was already saved stays.',
      ],
    ])('says in plain words for %s: %s', async (skipped, text) => {
      await open(resultOf([lineOf({ skipped })]));

      expect(textOf(lines()[0].querySelector('.skipped'))).toBe(text);
    });

    it.each(['Sleeping', 'constructor', 'toString'])('gives a generic text for the unknown value %s', async (skipped) => {
      await open(resultOf([lineOf({ skipped })]));

      expect(textOf(lines()[0].querySelector('.skipped'))).toBe('Skipped, reason unknown');
    });

    it('says nothing about skipping when the provider was not skipped', async () => {
      await open(resultOf([lineOf()]));

      expect(lines()[0].querySelector('.skipped')).toBeNull();
    });

    it('keeps the counts of a skipped provider, which say what was done before the stop', async () => {
      await open(resultOf([lineOf({ skipped: 'TestLimitReached', newModelsCount: 20 })]));

      expect(textOf(lines()[0].querySelector('.counts'))).toContain('Newly switched on: 20');
    });
  });

  describe('an incomplete list', () => {
    it('says that nothing was switched off', async () => {
      await open(resultOf([lineOf({ listIncomplete: true })]));

      expect(textOf(lines()[0].querySelector('.incomplete'))).toBe("The provider's list was incomplete, so nothing was switched off.");
    });

    it('says nothing when the list was complete', async () => {
      await open(resultOf([lineOf()]));

      expect(lines()[0].querySelector('.incomplete')).toBeNull();
    });

    it('can say both, a skip and an incomplete list', async () => {
      await open(resultOf([lineOf({ skipped: 'TestLimitReached', listIncomplete: true })]));

      expect(lines()[0].querySelector('.skipped')).not.toBeNull();
      expect(lines()[0].querySelector('.incomplete')).not.toBeNull();
    });
  });

  it('says that there was nothing to update when no provider is switched on', async () => {
    await open(resultOf([]));

    expect(lines().length).toBe(0);
    expect(textOf(host.querySelector('#model-sync-empty'))).toBe('No provider is switched on, so there was nothing to update.');
    expect(textOf(host.querySelector('#model-sync-summary'))).toBe('New models switched on: 0. New but switched off: 0. Switched off: 0.');
  });

  describe('the default model and providers that are switched off', () => {
    it('names the model the update made the default', async () => {
      await open({ ...resultOf([lineOf({ newModelsCount: 2 })]), defaultModelName: 'DeepSeek Flash' });

      expect(textOf(host.querySelector('#model-sync-default'))).toBe('Default model set to: DeepSeek Flash');
    });

    it('says nothing about a default when the update set none', async () => {
      await open({ ...resultOf([lineOf()]), defaultModelName: null });

      expect(host.querySelector('#model-sync-default')).toBeNull();
    });

    it('names each provider that holds a key but is switched off, instead of the generic sentence', async () => {
      await open({ ...resultOf([]), switchedOffProvidersWithKey: ['deepseek', 'gone-ai'] });

      const offLines = Array.from(host.querySelectorAll('#model-sync-switched-off li')).map((line) => textOf(line));
      expect(offLines).toEqual(['DeepSeek has a key but is switched off.', 'gone-ai has a key but is switched off.']);
      expect(host.querySelector('#model-sync-empty')).toBeNull();
    });
  });

  it('uses no colour alone: every note has an icon that a screen reader skips, and the text', async () => {
    await open(resultOf([lineOf({ skipped: 'NoKey', listIncomplete: true })]));

    const notes = Array.from(host.querySelectorAll('.note'));
    expect(notes.length).toBe(2);
    for (const note of notes) {
      expect(note.querySelector('fa-icon')?.getAttribute('aria-hidden')).toBe('true');
      expect(textOf(note).length).toBeGreaterThan(0);
    }
  });
});
