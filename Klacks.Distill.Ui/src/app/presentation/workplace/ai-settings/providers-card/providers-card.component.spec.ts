// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { LlmProvider } from '../../../../domain/models/llm/llm-provider.interface';
import { englishTranslation, providerOf, settle, textOf, useEnglish } from '../../../../testing/ai-settings.testing';
import { ProviderEditDialogComponent } from './provider-edit-dialog/provider-edit-dialog.component';
import { ProvidersCardComponent } from './providers-card.component';

describe('ProvidersCardComponent', () => {
  let fixture: ComponentFixture<ProvidersCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (providers: readonly LlmProvider[]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ProvidersCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), AiSettingsPageService, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(AiSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush(providers);
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/settings').flush({ noteLanguage: 'de', dailyTokenBudget: 1, tokensUsedToday: 0 });
    fixture = TestBed.createComponent(ProvidersCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('tbody tr'));
  const cells = (row: HTMLElement): string[] => Array.from(row.querySelectorAll('td')).map((cell) => textOf(cell));

  afterEach(() => http.verify());

  it('lists every provider with name, address, key state and the enabled state', async () => {
    await open([
      providerOf(),
      providerOf({ providerId: 'ollama', providerName: 'Ollama', baseUrl: 'http://localhost:11434/v1/', requiresApiKey: false, hasApiKey: false, isEnabled: false }),
    ]);

    expect(Array.from(host.querySelectorAll('thead th')).map((header) => textOf(header))).toEqual([
      'Provider',
      'Address',
      'Key',
      'Enabled',
      '',
    ]);
    expect(cells(rows()[0]).slice(0, 4)).toEqual(['DeepSeek', 'https://api.deepseek.com/v1/', 'stored', 'Yes']);
    expect(cells(rows()[1]).slice(0, 4)).toEqual(['Ollama', 'http://localhost:11434/v1/', 'not needed', 'No']);
  });

  it('marks a missing key as a problem, not only by colour', async () => {
    await open([providerOf({ hasApiKey: false })]);

    const key = rows()[0].querySelector('.key-state') as HTMLElement;
    expect(textOf(key)).toBe('no key');
    expect(key.classList.contains('key-missing')).toBe(true);
  });

  it('says "no address" for a provider without an address', async () => {
    await open([providerOf({ baseUrl: null })]);

    expect(cells(rows()[0])[1]).toBe('no address');
  });

  it('states in one sentence next to the list that a cloud provider receives the text of the mails', async () => {
    await open([providerOf()]);

    const privacy = host.querySelector('.privacy') as HTMLElement;
    expect(textOf(privacy)).toContain('A provider in the cloud receives the text of your mails');
    expect(textOf(privacy)).toContain('on your own computer');
    expect(host.querySelector('.table-wrap')?.previousElementSibling).toBe(privacy);
  });

  it('never shows a key, only whether one is stored', async () => {
    await open([providerOf({ hasApiKey: true })]);

    expect(host.querySelector('input')).toBeNull();
  });

  it('says so when Distill knows no provider', async () => {
    await open([]);

    expect(textOf(host.querySelector('.empty'))).toContain('does not know any provider yet');
  });

  it('opens the edit dialog for the provider of the row, with the injector of the page', async () => {
    await open([providerOf(), providerOf({ providerId: 'openai', providerName: 'OpenAI' })]);
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result: Promise.resolve(true) } as unknown as NgbModalRef);

    (rows()[1].querySelector('button') as HTMLButtonElement).click();

    expect(modalOpen).toHaveBeenCalledTimes(1);
    expect(modalOpen.mock.calls[0][0]).toBe(ProviderEditDialogComponent);
    expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
    expect(configure).toHaveBeenCalledWith(expect.objectContaining({ providerId: 'openai' }));
  });

  it('names the provider in the label of its edit button', async () => {
    await open([providerOf()]);

    expect((rows()[0].querySelector('button') as HTMLButtonElement).getAttribute('aria-label')).toBe('Edit provider "DeepSeek"');
  });
});
