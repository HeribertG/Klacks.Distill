// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbConfig, NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { sessionExpiredInterceptor } from '../../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../../application/session/session.service';
import { LlmProvider } from '../../../../domain/models/llm/llm-provider.interface';
import { providerOf } from '../../../../testing/ai-settings.testing';
import { SECRET_KEY, settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { modalAccessibleName } from '../../../../testing/real-modal.testing';
import { ToastService } from '../../../toast/toast.service';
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

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.provider-row'));
  const stateOf = (row: HTMLElement, selector: string): HTMLElement => row.querySelector(selector) as HTMLElement;

  afterEach(() => http.verify());

  it('lists every provider with name, address, key state and the enabled state, as icons with a hidden text and a tooltip', async () => {
    await open([
      providerOf(),
      providerOf({ providerId: 'ollama', providerName: 'Ollama', baseUrl: 'http://localhost:11434/v1/', requiresApiKey: false, hasApiKey: false, isEnabled: false }),
    ]);

    expect(host.querySelector('h3')?.textContent?.trim()).toBe('Providers');
    expect(textOf(rows()[0].querySelector('.name'))).toBe('DeepSeek');
    expect(textOf(rows()[0].querySelector('.address'))).toBe('https://api.deepseek.com/v1/');
    expect(textOf(stateOf(rows()[0], '.key-state'))).toBe('Key: stored');
    expect(stateOf(rows()[0], '.key-state').getAttribute('title')).toBe('stored');
    expect(textOf(stateOf(rows()[0], '.enabled-state'))).toBe('Enabled: Yes');
    expect(stateOf(rows()[0], '.enabled-state').getAttribute('title')).toBe('Provider switched on');
    expect(textOf(rows()[1].querySelector('.name'))).toBe('Ollama');
    expect(textOf(rows()[1].querySelector('.address'))).toBe('http://localhost:11434/v1/');
    expect(textOf(stateOf(rows()[1], '.key-state'))).toBe('Key: not needed');
    expect(textOf(stateOf(rows()[1], '.enabled-state'))).toBe('Enabled: No');
    expect(stateOf(rows()[1], '.enabled-state').getAttribute('title')).toBe('Provider switched off');
  });

  it('draws the three key states with three different shapes, not only colours', async () => {
    await open([
      providerOf({ providerId: 'a' }),
      providerOf({ providerId: 'b', hasApiKey: false }),
      providerOf({ providerId: 'c', requiresApiKey: false, hasApiKey: false }),
    ]);

    const shapes = rows().map((row) => stateOf(row, '.key-state svg').getAttribute('data-icon'));
    expect(new Set(shapes).size).toBe(3);
  });

  it('marks a missing key as a problem, not only by colour', async () => {
    await open([providerOf({ hasApiKey: false })]);

    const key = rows()[0].querySelector('.key-state') as HTMLElement;
    expect(textOf(key)).toBe('Key: no key');
    expect(key.classList.contains('key-missing')).toBe(true);
  });

  it('says "no address" for a provider without an address', async () => {
    await open([providerOf({ baseUrl: null })]);

    expect(textOf(rows()[0].querySelector('.address'))).toBe('no address');
  });

  it('states in one sentence next to the list that a cloud provider receives the text of the mails', async () => {
    await open([providerOf()]);

    const privacy = host.querySelector('.privacy') as HTMLElement;
    expect(textOf(privacy)).toContain(
      'A provider in the cloud receives the text of your mails and, for Slack accounts in the mode "Summarise with AI", the chat messages with up to three earlier messages of the conversation and the names of their senders',
    );
    expect(textOf(privacy)).toContain('on your own computer');
    expect(privacy.nextElementSibling?.classList.contains('rows')).toBe(true);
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
      .mockReturnValue({ componentInstance: { configure }, result: Promise.resolve(true), dismiss: vi.fn() } as unknown as NgbModalRef);

    (rows()[1].querySelector('button.edit-button') as HTMLButtonElement).click();

    expect(modalOpen).toHaveBeenCalledTimes(1);
    expect(modalOpen.mock.calls[0][0]).toBe(ProviderEditDialogComponent);
    expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
    expect(configure).toHaveBeenCalledWith(expect.objectContaining({ providerId: 'openai' }));
  });

  it('names the provider in the label of its edit button', async () => {
    await open([providerOf()]);

    const edit = rows()[0].querySelector('button.edit-button') as HTMLButtonElement;
    expect(edit.getAttribute('aria-label')).toBe('Edit provider "DeepSeek"');
    expect(edit.getAttribute('title')).toBe('Edit provider "DeepSeek"');
    expect(textOf(edit)).toBe('');
  });
});

describe('ProvidersCardComponent with the real edit dialog', () => {
  let fixture: ComponentFixture<ProvidersCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let opened: ReturnType<typeof vi.spyOn>;

  const withoutAnimation = (): NgbConfig => Object.assign(new NgbConfig(), { animation: false });
  const open = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ProvidersCardComponent],
      providers: [
        provideHttpClient(withInterceptors([sessionExpiredInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
        AiSettingsPageService,
        englishTranslation(),
        { provide: NgbConfig, useFactory: withoutAnimation },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    opened = vi.spyOn(TestBed.inject(NgbModal), 'open');
    TestBed.inject(AiSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush([providerOf()]);
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/settings').flush({ noteLanguage: 'de', dailyTokenBudget: 1, tokensUsedToday: 0 });
    fixture = TestBed.createComponent(ProvidersCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const nextFrame = (): Promise<void> => new Promise((resolve) => requestAnimationFrame(() => resolve()));
  const render = async (): Promise<void> => {
    TestBed.inject(ApplicationRef).tick();
    await settle(fixture);
    TestBed.inject(ApplicationRef).tick();
  };
  const inModal = <T extends HTMLElement>(selector: string): T => document.body.querySelector(selector) as T;
  const modalOpen = (): boolean => document.body.querySelector('ngb-modal-window') !== null;
  const dialog = (): ProviderEditDialogComponent => (opened.mock.results[0].value as NgbModalRef).componentInstance as ProviderEditDialogComponent;
  const pressEscape = async (): Promise<void> => {
    inModal('ngb-modal-window').dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await nextFrame();
    await render();
  };
  const openDialogAndType = async (): Promise<void> => {
    (host.querySelector('li.provider-row button.edit-button') as HTMLButtonElement).click();
    await render();
    typeInto(inModal<HTMLInputElement>('#provider-edit-key'), SECRET_KEY);
    await render();
  };
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('does not close with Esc while the save runs, and the save still ends as the owner saw it (saved, toast, closed)', async () => {
    await open();
    await openDialogAndType();
    inModal<HTMLButtonElement>('#provider-edit-submit').click();
    await render();
    const request = http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' });

    await pressEscape();

    expect(modalOpen()).toBe(true);
    expect(inModal<HTMLButtonElement>('#provider-edit-cancel').disabled).toBe(true);
    request.flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf()]));
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    await render();
    expect(modalOpen()).toBe(false);
    expect(toastTexts()).toEqual(['Saved.']);
  });

  it('closes with Esc while nothing runs, and the typed key is gone from the field and the model', async () => {
    await open();
    await openDialogAndType();
    const instance = dialog();
    expect(instance.apiKey()).toBe(SECRET_KEY);

    await pressEscape();

    expect(modalOpen()).toBe(false);
    expect(instance.apiKey()).toBe('');
    expect(document.body.innerHTML).not.toContain(SECRET_KEY);
    expect(toastTexts()).toEqual([]);
  });

  it('is named by its title', async () => {
    await open();
    await openDialogAndType();

    expect(modalAccessibleName()).toBe('Edit provider "DeepSeek"');
  });

  it('closes when the page ends during the save (browser back), with no toast and no key left', async () => {
    await open();
    await openDialogAndType();
    const instance = dialog();
    inModal<HTMLButtonElement>('#provider-edit-submit').click();
    await render();

    fixture.destroy();
    await render();

    expect(modalOpen()).toBe(false);
    expect(instance.apiKey()).toBe('');
    expect(toastTexts()).toEqual([]);
  });

  it('is closed by the session interceptor when the session ends during the save (401), with no toast and no key left', async () => {
    await open();
    await openDialogAndType();
    const instance = dialog();
    inModal<HTMLButtonElement>('#provider-edit-submit').click();
    await render();

    http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' }).flush(null, { status: 401, statusText: 'Unauthorized' });
    await render();

    expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
    expect(modalOpen()).toBe(false);
    expect(toastTexts()).toEqual([]);
    expect(instance.apiKey()).toBe('');
  });
});
