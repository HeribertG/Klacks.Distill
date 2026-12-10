// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ApplicationRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbConfig, NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { ChannelSetupGuideService } from '../../../../application/channel-setup/channel-setup-guide.service';
import { sessionExpiredInterceptor } from '../../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../../application/session/session.service';
import { LlmModel } from '../../../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../../../domain/models/llm/llm-provider.interface';
import { modelOf, providerOf } from '../../../../testing/ai-settings.testing';
import { SECRET_KEY, settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { modalAccessibleName } from '../../../../testing/real-modal.testing';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../../toast/toast.service';
import { ProviderAddDialogComponent } from './provider-add-dialog/provider-add-dialog.component';
import { ProviderDiscoverDialogComponent } from './provider-discover-dialog/provider-discover-dialog.component';
import { ProviderEditDialogComponent } from './provider-edit-dialog/provider-edit-dialog.component';
import { ProvidersCardComponent } from './providers-card.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('ProvidersCardComponent', () => {
  let fixture: ComponentFixture<ProvidersCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let offerAfterAiStep: ReturnType<typeof vi.fn>;

  const open = async (providers: readonly LlmProvider[], models: readonly LlmModel[] = []): Promise<void> => {
    offerAfterAiStep = vi.fn();
    TestBed.configureTestingModule({
      imports: [ProvidersCardComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        AiSettingsPageService,
        englishTranslation(),
        { provide: ChannelSetupGuideService, useValue: { offerAfterAiStep } },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(AiSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush(providers);
    http.expectOne('/api/llm/models').flush(models);
    http.expectOne('/api/settings').flush({ noteLanguage: 'de', dailyTokenBudget: 1, tokensUsedToday: 0 });
    fixture = TestBed.createComponent(ProvidersCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.provider-row'));
  const trashOf = (row: HTMLElement): HTMLButtonElement => row.querySelector('button.delete-button') as HTMLButtonElement;
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));
  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { modalOpen, configure };
  };
  const afterClick = async (): Promise<void> => {
    await settle(fixture);
    await Promise.resolve();
    await settle(fixture);
  };
  const flushReloads = (providers: readonly LlmProvider[], models: readonly LlmModel[]): void => {
    http.match('/api/llm/providers').forEach((request) => request.flush(providers));
    http.match('/api/llm/models').forEach((request) => request.flush(models));
  };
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

    const privacy = host.querySelector('#providers-privacy') as HTMLElement;
    expect(textOf(privacy)).toContain(
      'A provider in the cloud receives the text of your mails and, for Slack accounts in the mode "Summarise with AI", the chat messages with up to three earlier messages of the conversation and the names of their senders',
    );
    expect(textOf(privacy)).toContain('on your own computer');
    expect(privacy.closest('app-explanation')?.nextElementSibling?.classList.contains('rows')).toBe(true);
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

  describe('the channel setup guide after a saved key', () => {
    const SYNC_URL = '/api/llm/providers/deepseek/models/sync';
    const dialogOf = (result: Promise<unknown>): NgbModalRef =>
      ({ componentInstance: { configure: vi.fn() }, result, dismiss: vi.fn() }) as unknown as NgbModalRef;
    const saveKeyThroughEditDialog = async (resultDialog: Promise<unknown>): Promise<ReturnType<typeof vi.spyOn>> => {
      const modalOpen = vi
        .spyOn(TestBed.inject(NgbModal), 'open')
        .mockReturnValueOnce(dialogOf(Promise.resolve({ keySavedFor: 'deepseek' })))
        .mockReturnValueOnce(dialogOf(resultDialog));
      (rows()[0].querySelector('button.edit-button') as HTMLButtonElement).click();
      await afterClick();
      return modalOpen;
    };
    const flushSyncReloads = async (): Promise<void> => {
      http.match('/api/llm/models').forEach((request) => request.flush([]));
      http.match('/api/llm/models/sync-log?limit=20').forEach((request) => request.flush([]));
      await afterClick();
    };

    it('after a key was saved and the model update answered, the guide is offered once the result dialog closed, never behind it', async () => {
      await open([providerOf()]);
      let closeResult: (value: unknown) => void = () => undefined;
      const modalOpen = await saveKeyThroughEditDialog(new Promise((resolve) => (closeResult = resolve)));
      http.expectOne({ method: 'POST', url: SYNC_URL }).flush({ syncedAt: '2026-12-07T10:00:00Z', providers: [], switchedOffProvidersWithKey: [] });
      await flushSyncReloads();

      expect(modalOpen).toHaveBeenCalledTimes(2);
      expect(offerAfterAiStep).not.toHaveBeenCalled();

      closeResult(true);
      await afterClick();

      expect(offerAfterAiStep).toHaveBeenCalledTimes(1);
    });

    it('offers the guide also when the result dialog is dismissed, without an unhandled rejection', async () => {
      await open([providerOf()]);
      let dismissResult: (reason: unknown) => void = () => undefined;
      await saveKeyThroughEditDialog(new Promise((_, reject) => (dismissResult = reject)));
      http.expectOne({ method: 'POST', url: SYNC_URL }).flush({ syncedAt: '2026-12-07T10:00:00Z', providers: [], switchedOffProvidersWithKey: [] });
      await flushSyncReloads();

      dismissResult(new Error('dismissed'));
      await afterClick();

      expect(offerAfterAiStep).toHaveBeenCalledTimes(1);
    });

    it('reads nothing when the model update failed', async () => {
      await open([providerOf()]);
      const modalOpen = await saveKeyThroughEditDialog(Promise.resolve(true));
      http.expectOne({ method: 'POST', url: SYNC_URL }).flush(null, { status: 500, statusText: 'Server Error' });
      await flushSyncReloads();

      expect(modalOpen).toHaveBeenCalledTimes(1);
      expect(offerAfterAiStep).not.toHaveBeenCalled();
    });
  });

  describe('add', () => {
    it('is a round plus icon in the header with a tooltip and an accessible name, no text', async () => {
      await open([providerOf()]);

      const add = host.querySelector('.card-head button.add-provider') as HTMLButtonElement;
      expect(add.getAttribute('title')).toBe('Add provider');
      expect(add.getAttribute('aria-label')).toBe('Add provider');
      expect(textOf(add)).toBe('');
      expect(add.querySelector('svg')?.getAttribute('data-icon')).toBe('plus');
      expect(add.classList.contains('icon-command')).toBe(true);
      expect(add.disabled).toBe(false);
    });

    it('is marked as the next step only while the list is empty', async () => {
      await open([]);
      expect(host.querySelector('button.add-provider')?.classList.contains('tone-attention')).toBe(true);
    });

    it('is not marked when a provider exists', async () => {
      await open([providerOf()]);
      expect(host.querySelector('button.add-provider')?.classList.contains('tone-attention')).toBe(false);
    });

    it('is there although Distill knows no provider yet, and the empty text points to it', async () => {
      await open([]);

      expect(host.querySelector('.card-head button.add-provider')).not.toBeNull();
      expect(textOf(host.querySelector('.empty'))).toContain('Add one with the plus icon of the card');
    });

    it('opens the add dialog with the injector of the page', async () => {
      await open([providerOf()]);
      const { modalOpen } = mockModal(Promise.resolve(true));

      (host.querySelector('.add-provider') as HTMLButtonElement).click();

      expect(modalOpen).toHaveBeenCalledTimes(1);
      expect(modalOpen.mock.calls[0][0]).toBe(ProviderAddDialogComponent);
      expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
    });

    it('drops the text of an earlier refusal when the dialog opens', async () => {
      await open([providerOf()], [modelOf({ isDefault: false })]);
      mockModal(Promise.resolve(true));
      trashOf(rows()[0]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/deepseek' }).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      flushReloads([providerOf()], []);
      await settle(fixture);
      expect(alertText()).toContain('default model');

      (host.querySelector('.add-provider') as HTMLButtonElement).click();
      await settle(fixture);

      expect(alertText()).toBe('');
    });
  });

  describe('discover', () => {
    it('is a round magnifier icon in the header next to the plus, with a tooltip and an accessible name, no text', async () => {
      await open([providerOf()]);

      const discover = host.querySelector('.card-head button.discover-providers') as HTMLButtonElement;
      expect(discover.getAttribute('title')).toBe('Discover providers');
      expect(discover.getAttribute('aria-label')).toBe('Discover providers');
      expect(textOf(discover)).toBe('');
      expect(discover.querySelector('svg')?.getAttribute('data-icon')).toBe('magnifying-glass');
      expect(discover.classList.contains('icon-command')).toBe(true);
      expect(discover.disabled).toBe(false);
      expect(discover.nextElementSibling).toBe(host.querySelector('.card-head button.add-provider'));
    });

    it('is there although Distill knows no provider yet', async () => {
      await open([]);

      expect(host.querySelector('.card-head button.discover-providers')).not.toBeNull();
    });

    it('opens the discover dialog with the injector of the page', async () => {
      await open([providerOf()]);
      const { modalOpen } = mockModal(Promise.resolve(true));

      (host.querySelector('.discover-providers') as HTMLButtonElement).click();

      expect(modalOpen).toHaveBeenCalledTimes(1);
      expect(modalOpen.mock.calls[0][0]).toBe(ProviderDiscoverDialogComponent);
      expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
    });

    it('drops the text of an earlier refusal when the dialog opens', async () => {
      await open([providerOf()], [modelOf({ isDefault: false })]);
      mockModal(Promise.resolve(true));
      trashOf(rows()[0]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/deepseek' }).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      flushReloads([providerOf()], []);
      await settle(fixture);
      expect(alertText()).toContain('default model');

      (host.querySelector('.discover-providers') as HTMLButtonElement).click();
      await settle(fixture);

      expect(alertText()).toBe('');
    });
  });

  describe('delete', () => {
    const PROVIDERS = [providerOf(), providerOf({ providerId: 'openai', providerName: 'OpenAI' })];

    it('is a trash icon per row with a tooltip and an accessible name that names the provider, no text', async () => {
      await open(PROVIDERS);

      for (const [index, name] of ['DeepSeek', 'OpenAI'].entries()) {
        const trash = trashOf(rows()[index]);
        expect(trash.getAttribute('title')).toBe(`Delete provider "${name}"`);
        expect(trash.getAttribute('aria-label')).toBe(`Delete provider "${name}"`);
        expect(textOf(trash)).toBe('');
        expect(trash.querySelector('svg')?.getAttribute('data-icon')).toBe('trash');
        expect(trash.classList.contains('tone-danger')).toBe(true);
        expect(trash.disabled).toBe(false);
      }
    });

    it('is off, with the reason as tooltip and accessible name, for the provider of the default model only', async () => {
      await open(PROVIDERS, [
        modelOf({ modelId: 'chat', providerId: 'deepseek', isDefault: true }),
        modelOf({ modelId: 'gpt', providerId: 'openai', isDefault: false }),
      ]);

      const blocked = trashOf(rows()[0]);
      expect(blocked.disabled).toBe(true);
      expect(blocked.getAttribute('title')).toBe(
        'Provider "DeepSeek" cannot be deleted: one of its models is the default model. First choose another default model in the card "Models".',
      );
      expect(blocked.getAttribute('aria-label')).toBe(blocked.getAttribute('title'));
      expect(trashOf(rows()[1]).disabled).toBe(false);
      expect(trashOf(rows()[1]).getAttribute('title')).toBe('Delete provider "OpenAI"');
    });

    it('sends nothing and opens no question when the trash of the default model provider is clicked', async () => {
      await open(PROVIDERS, [modelOf({ providerId: 'deepseek', isDefault: true })]);
      const { modalOpen } = mockModal(Promise.resolve(true));

      trashOf(rows()[0]).click();
      await afterClick();

      expect(modalOpen).not.toHaveBeenCalled();
      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/deepseek' });
    });

    it('asks first, with the name of the provider and the warning about its models, and sends nothing before the answer', async () => {
      await open(PROVIDERS);
      const { modalOpen, configure } = mockModal(new Promise(() => undefined));

      trashOf(rows()[1]).click();
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'ai-settings.provider.delete-title',
        message: 'The provider "OpenAI" is deleted from Distill together with all its models and its stored key. This cannot be undone.',
        confirmKey: 'ai-settings.provider.delete',
      });
      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/openai' });
    });

    it('sends nothing when the question is cancelled, and allows the next action', async () => {
      await open(PROVIDERS);
      mockModal(Promise.reject(new Error('dismissed')));

      trashOf(rows()[1]).click();
      await afterClick();

      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/openai' });
      expect(trashOf(rows()[1]).disabled).toBe(false);
      expect(trashOf(rows()[0]).disabled).toBe(false);
    });

    it('disables every trash while the question is open, so only one delete runs at a time', async () => {
      await open(PROVIDERS);
      mockModal(new Promise(() => undefined));

      trashOf(rows()[1]).click();
      await settle(fixture);

      expect(trashOf(rows()[0]).disabled).toBe(true);
      expect(trashOf(rows()[1]).disabled).toBe(true);
    });

    it('deletes after the confirmation, reloads the providers and the models, and shows a toast', async () => {
      await open(PROVIDERS, [modelOf({ modelId: 'gpt', providerId: 'openai', isDefault: false })]);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' }).flush(null, NO_CONTENT);
      flushReloads([PROVIDERS[0]], []);
      await settle(fixture);

      expect(rows().length).toBe(1);
      expect(textOf(rows()[0].querySelector('.name'))).toBe('DeepSeek');
      expect(alertText()).toBe('');
      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Provider deleted.']);
    });

    it('sends one request when the answer is "yes" and allows the next action afterwards', async () => {
      await open(PROVIDERS);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      const deletes = http.match({ method: 'DELETE', url: '/api/llm/providers/openai' });
      expect(deletes.length).toBe(1);
      deletes[0].flush(null, NO_CONTENT);
      flushReloads(PROVIDERS, []);
      await settle(fixture);

      expect(trashOf(rows()[0]).disabled).toBe(false);
    });

    it('explains a 409 in plain words, shows no toast and reloads the lists', async () => {
      await open(PROVIDERS);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' }).flush(null, { status: 409, statusText: 'Conflict' });
      flushReloads(PROVIDERS, [modelOf({ providerId: 'openai', isDefault: true })]);
      await settle(fixture);

      expect(alertText()).toContain('is the default model');
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
      expect(trashOf(rows()[1]).disabled).toBe(true);
    });

    it('says that the provider is gone on a 404 and reloads the lists', async () => {
      await open(PROVIDERS);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' }).flush(null, { status: 404, statusText: 'Not Found' });
      flushReloads([PROVIDERS[0]], []);
      await settle(fixture);

      expect(alertText()).toContain('no longer exists');
      expect(rows().length).toBe(1);
    });

    it('says that Distill does not answer when the API is unreachable', async () => {
      await open(PROVIDERS);
      mockModal(Promise.resolve(true));

      trashOf(rows()[1]).click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/openai' }).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('Distill does not answer');
      expect(trashOf(rows()[1]).disabled).toBe(false);
    });
  });

  describe('the IT lock of a company server', () => {
    const lockAnswer = async (providerSettingsLocked: boolean): Promise<void> => {
      TestBed.inject(AiSettingsPageService).loadAdministration();
      http.expectOne('/api/llm/administration').flush({ providerSettingsLocked });
      await settle(fixture);
    };

    it('hides add, discover, edit and delete and shows the IT note when the provider settings are locked', async () => {
      await open([providerOf()]);
      await lockAnswer(true);

      expect(host.querySelector('.add-provider')).toBeNull();
      expect(host.querySelector('.discover-providers')).toBeNull();
      expect(host.querySelector('.edit-button')).toBeNull();
      expect(host.querySelector('.delete-button')).toBeNull();
      expect(rows().length).toBe(1);
      expect(textOf(host.querySelector('.locked-note'))).toBe(
        "Your company's IT has set the AI providers. You can see them here but not change them. You can still update and choose models.",
      );
    });

    it('shows only the IT note, not the empty text that points to the hidden plus, when the locked list is empty', async () => {
      await open([]);
      await lockAnswer(true);

      expect(host.querySelector('.empty')).toBeNull();
      expect(host.querySelector('.locked-note')).not.toBeNull();
    });

    it('keeps every command when nothing is locked', async () => {
      await open([providerOf()]);
      await lockAnswer(false);

      expect(host.querySelector('.add-provider')).not.toBeNull();
      expect(host.querySelector('.discover-providers')).not.toBeNull();
      expect(host.querySelector('.edit-button')).not.toBeNull();
      expect(host.querySelector('.delete-button')).not.toBeNull();
      expect(host.querySelector('.locked-note')).toBeNull();
    });

    it('keeps every command when the lock cannot be read (the API still refuses)', async () => {
      await open([providerOf()]);
      TestBed.inject(AiSettingsPageService).loadAdministration();
      http.expectOne('/api/llm/administration').flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(host.querySelector('.add-provider')).not.toBeNull();
      expect(host.querySelector('.locked-note')).toBeNull();
    });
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
        { provide: ChannelSetupGuideService, useValue: { offerAfterAiStep: vi.fn() } },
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

  const flushProviderSync = async (answer: object): Promise<void> => {
    http.expectOne({ method: 'POST', url: '/api/llm/providers/deepseek/models/sync' }).flush(answer);
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    http.match('/api/llm/models/sync-log?limit=20').forEach((entry) => entry.flush([]));
    await render();
  };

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
    await flushProviderSync({ syncedAt: '2026-12-07T10:00:00Z', providers: [], switchedOffProvidersWithKey: [] });
  });

  it('switches the provider on with the saved key, fetches and tests its models at once and shows the result with the new default', async () => {
    await open();
    await openDialogAndType();
    expect(inModal<HTMLInputElement>('#provider-edit-enabled').checked).toBe(true);
    inModal<HTMLButtonElement>('#provider-edit-submit').click();
    await render();
    const request = http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' });
    expect((request.request.body as { isEnabled: boolean }).isEnabled).toBe(true);
    request.flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf()]));
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    await render();

    await flushProviderSync({
      syncedAt: '2026-12-07T10:00:00Z',
      providers: [{ providerId: 'deepseek', newModelsCount: 2, failedModelsCount: 0, deactivatedModelsCount: 0, skipped: null, listIncomplete: false }],
      defaultModelName: 'DeepSeek Flash',
      switchedOffProvidersWithKey: [],
    });

    expect(textOf(inModal('#model-sync-default'))).toBe('Default model set to: DeepSeek Flash');
  });

  it('says in the result that the provider refused a wrong key', async () => {
    await open();
    await openDialogAndType();
    inModal<HTMLButtonElement>('#provider-edit-submit').click();
    await render();
    http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' }).flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf()]));
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    await render();

    await flushProviderSync({
      syncedAt: '2026-12-07T10:00:00Z',
      providers: [{ providerId: 'deepseek', newModelsCount: 0, failedModelsCount: 0, deactivatedModelsCount: 0, skipped: 'KeyRejected', listIncomplete: false }],
      defaultModelName: null,
      switchedOffProvidersWithKey: [],
    });

    expect(textOf(inModal('.skipped'))).toContain('The provider refused the key.');
  });

  it('fetches no models when the save carried no key', async () => {
    await open();
    (host.querySelector('li.provider-row button.edit-button') as HTMLButtonElement).click();
    await render();
    inModal<HTMLButtonElement>('#provider-edit-submit').click();
    await render();
    http.expectOne({ method: 'PUT', url: '/api/llm/providers/deepseek' }).flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf()]));
    http.match('/api/llm/models').forEach((entry) => entry.flush([]));
    await render();

    http.expectNone({ method: 'POST', url: '/api/llm/providers/deepseek/models/sync' });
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

  describe('the add dialog', () => {
    const openAddDialog = async (): Promise<void> => {
      (host.querySelector('button.add-provider') as HTMLButtonElement).click();
      await render();
    };
    const addDialog = (): ProviderAddDialogComponent => (opened.mock.results[0].value as NgbModalRef).componentInstance as ProviderAddDialogComponent;

    it('opens from the plus icon and is named by its title', async () => {
      await open();

      await openAddDialog();

      expect(modalOpen()).toBe(true);
      expect(modalAccessibleName()).toBe('Add provider');
    });

    it('closes with Esc while nothing runs, and the typed key is gone from the field and the model', async () => {
      await open();
      await openAddDialog();
      typeInto(inModal<HTMLInputElement>('#provider-add-key'), SECRET_KEY);
      await render();
      const instance = addDialog();
      expect(instance.apiKey()).toBe(SECRET_KEY);

      await pressEscape();

      expect(modalOpen()).toBe(false);
      expect(instance.apiKey()).toBe('');
      expect(document.body.innerHTML).not.toContain(SECRET_KEY);
      expect(toastTexts()).toEqual([]);
    });

    it('does not close with Esc while the save runs, and then saves, shows the toast, closes and lists the new provider', async () => {
      await open();
      await openAddDialog();
      typeInto(inModal<HTMLInputElement>('#provider-add-id'), 'my-ai');
      typeInto(inModal<HTMLInputElement>('#provider-add-name'), 'My AI');
      typeInto(inModal<HTMLInputElement>('#provider-add-key'), SECRET_KEY);
      await render();
      inModal<HTMLButtonElement>('#provider-add-submit').click();
      await render();
      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers' });
      expect((request.request.body as { apiKey: string }).apiKey).toBe(SECRET_KEY);

      await pressEscape();

      expect(modalOpen()).toBe(true);
      expect(inModal<HTMLButtonElement>('#provider-add-cancel').disabled).toBe(true);
      request.flush(null, { status: 204, statusText: 'No Content' });
      http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf(), providerOf({ providerId: 'my-ai', providerName: 'My AI', isEnabled: false })]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
      await render();
      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual(['Saved.']);
      expect(host.querySelectorAll('li.provider-row').length).toBe(2);
      expect(document.body.innerHTML).not.toContain(SECRET_KEY);
      http.expectOne({ method: 'POST', url: '/api/llm/providers/my-ai/models/sync' }).flush({ syncedAt: '2026-12-07T10:00:00Z', providers: [] });
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
      http.match('/api/llm/models/sync-log?limit=20').forEach((entry) => entry.flush([]));
      await render();
    });

    it('closes when the page ends during the save, with no toast and no key left', async () => {
      await open();
      await openAddDialog();
      typeInto(inModal<HTMLInputElement>('#provider-add-id'), 'my-ai');
      typeInto(inModal<HTMLInputElement>('#provider-add-name'), 'My AI');
      typeInto(inModal<HTMLInputElement>('#provider-add-key'), SECRET_KEY);
      await render();
      const instance = addDialog();
      inModal<HTMLButtonElement>('#provider-add-submit').click();
      await render();

      fixture.destroy();
      await render();

      expect(modalOpen()).toBe(false);
      expect(instance.apiKey()).toBe('');
      expect(toastTexts()).toEqual([]);
    });

    it('is closed by the session interceptor when the session ends during the save (401), with no toast and no key left', async () => {
      await open();
      await openAddDialog();
      typeInto(inModal<HTMLInputElement>('#provider-add-id'), 'my-ai');
      typeInto(inModal<HTMLInputElement>('#provider-add-name'), 'My AI');
      typeInto(inModal<HTMLInputElement>('#provider-add-key'), SECRET_KEY);
      await render();
      const instance = addDialog();
      inModal<HTMLButtonElement>('#provider-add-submit').click();
      await render();

      http.expectOne({ method: 'POST', url: '/api/llm/providers' }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await render();

      expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([]);
      expect(instance.apiKey()).toBe('');
    });
  });

  describe('the discover dialog', () => {
    const openDiscoverDialog = async (): Promise<void> => {
      (host.querySelector('button.discover-providers') as HTMLButtonElement).click();
      await render();
    };
    const candidates = {
      webSearch: 'NotAvailable',
      candidates: [
        { providerId: 'groq', providerName: 'Groq', baseUrl: 'https://api.groq.com/openai/v1/', requiresApiKey: true, connectivity: 'Reachable' },
        { providerId: 'xai', providerName: 'xAI', baseUrl: 'https://api.x.ai/v1/', requiresApiKey: true, connectivity: 'Unreachable' },
      ],
    };

    it('opens from the magnifier icon, is named by its title and asks the API', async () => {
      await open();

      await openDiscoverDialog();

      expect(modalOpen()).toBe(true);
      expect(modalAccessibleName()).toBe('Discover providers');
      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush(candidates);
      await render();
      expect(document.body.querySelectorAll('ngb-modal-window li.candidate').length).toBe(2);
    });

    it('closes with Esc while the list loads, and the request is dropped', async () => {
      await open();
      await openDiscoverDialog();
      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' });

      await pressEscape();

      expect(modalOpen()).toBe(false);
      expect(request.cancelled).toBe(true);
    });

    it('does not close with Esc while the providers are created, and then lists them, reloads and shows the toast', async () => {
      await open();
      await openDiscoverDialog();
      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush(candidates);
      await render();
      inModal<HTMLInputElement>('ngb-modal-window li.candidate input[type="checkbox"]').click();
      await render();
      inModal<HTMLButtonElement>('#provider-discover-adopt').click();
      await render();
      const request = http.expectOne({ method: 'POST', url: '/api/llm/providers' });

      await pressEscape();

      expect(modalOpen()).toBe(true);
      expect(inModal<HTMLButtonElement>('#provider-discover-cancel').disabled).toBe(true);
      request.flush(null, { status: 204, statusText: 'No Content' });
      http.match('/api/llm/providers').forEach((entry) => entry.flush([providerOf(), providerOf({ providerId: 'groq', providerName: 'Groq', isEnabled: false })]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
      await render();
      expect(modalOpen()).toBe(true);
      expect(textOf(inModal('#provider-discover-results'))).toBe('Groq added');
      expect(toastTexts()).toEqual(['Providers added: 1.']);
      expect(host.querySelectorAll('li.provider-row').length).toBe(2);

      inModal<HTMLButtonElement>('#provider-discover-close').click();
      await render();
      expect(modalOpen()).toBe(false);
    });

    it('closes when the page ends during the creating, with no toast and no further request', async () => {
      await open();
      await openDiscoverDialog();
      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush(candidates);
      await render();
      inModal<HTMLInputElement>('ngb-modal-window li.candidate input[type="checkbox"]').click();
      await render();
      inModal<HTMLButtonElement>('#provider-discover-adopt').click();
      await render();

      fixture.destroy();
      await render();

      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([]);
    });

    it('is closed by the session interceptor when the session ends while the list loads (401), with no text', async () => {
      await open();
      await openDiscoverDialog();

      http.expectOne({ method: 'POST', url: '/api/llm/providers/discover' }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await render();

      expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
      expect(modalOpen()).toBe(false);
      expect(toastTexts()).toEqual([]);
    });
  });

  describe('the delete question', () => {
    const openQuestion = async (): Promise<void> => {
      (host.querySelector('li.provider-row button.delete-button') as HTMLButtonElement).click();
      await render();
    };

    it('is named by its title and says that the models go with the provider', async () => {
      await open();

      await openQuestion();

      expect(modalAccessibleName()).toBe('Delete the provider?');
      expect(textOf(inModal('ngb-modal-window .modal-body'))).toBe(
        'The provider "DeepSeek" is deleted from Distill together with all its models and its stored key. This cannot be undone.',
      );
    });

    it('sends nothing when it is closed with Esc or when the page ends', async () => {
      await open();
      await openQuestion();

      await pressEscape();
      expect(modalOpen()).toBe(false);
      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/deepseek' });

      await openQuestion();
      fixture.destroy();
      await render();
      expect(modalOpen()).toBe(false);
      http.expectNone({ method: 'DELETE', url: '/api/llm/providers/deepseek' });
    });

    it('deletes through the real question: the confirm button sends DELETE, the lists reload and the toast follows', async () => {
      await open();
      await openQuestion();

      inModal<HTMLButtonElement>('ngb-modal-window .btn-danger').click();
      await render();
      http.expectOne({ method: 'DELETE', url: '/api/llm/providers/deepseek' }).flush(null, { status: 204, statusText: 'No Content' });
      http.match('/api/llm/providers').forEach((entry) => entry.flush([]));
      http.match('/api/llm/models').forEach((entry) => entry.flush([]));
      await render();

      expect(modalOpen()).toBe(false);
      expect(host.querySelectorAll('li.provider-row').length).toBe(0);
      expect(toastTexts()).toEqual(['Provider deleted.']);
    });
  });
});
