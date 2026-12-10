// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { ChannelSetupGuideService } from '../../../../application/channel-setup/channel-setup-guide.service';
import { sessionExpiredInterceptor } from '../../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../../application/session/session.service';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../../testing/real-modal.testing';
import { LlmModel } from '../../../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../../../domain/models/llm/llm-provider.interface';
import { modelOf, providerOf } from '../../../../testing/ai-settings.testing';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../../toast/toast.service';
import { ModelAddDialogComponent } from './model-add-dialog/model-add-dialog.component';
import { ModelSyncResultDialogComponent } from './model-sync-result-dialog/model-sync-result-dialog.component';
import { ModelsCardComponent } from './models-card.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const PROVIDERS = [providerOf(), providerOf({ providerId: 'ollama', providerName: 'Ollama (local)' })];
const MODELS = [
  modelOf({ modelId: 'chat', modelName: 'Chat', isDefault: true }),
  modelOf({ modelId: 'llama', modelName: 'Llama 3', apiModelId: 'meta/llama-3', providerId: 'ollama', isEnabled: false }),
];

describe('ModelsCardComponent', () => {
  let fixture: ComponentFixture<ModelsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let offerAfterAiStep: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    offerAfterAiStep = vi.fn();
  });

  const open = async (models: readonly LlmModel[] = MODELS, providers: readonly LlmProvider[] = PROVIDERS): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ModelsCardComponent],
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
    fixture = TestBed.createComponent(ModelsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.model-row'));
  const buttonOf = (row: HTMLElement, label: 'Use as default' | 'Delete'): HTMLButtonElement | undefined =>
    row.querySelector<HTMLButtonElement>(label === 'Delete' ? 'button.delete-button' : 'button.make-default-button') ?? undefined;
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));
  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { modalOpen, configure };
  };
  const flushModels = (models: readonly LlmModel[] = MODELS): void => {
    http.match('/api/llm/models').forEach((request) => request.flush(models));
  };
  const afterClick = async (): Promise<void> => {
    await settle(fixture);
    await Promise.resolve();
    await settle(fixture);
  };

  afterEach(() => http.verify());

  describe('the list', () => {
    it('shows name, provider with the model at the provider, the default star and the enabled state', async () => {
      await open();

      expect(host.querySelector('h3')?.textContent?.trim()).toBe('Models');
      expect(textOf(rows()[0].querySelector('.name'))).toBe('Chat');
      expect(textOf(rows()[0].querySelector('.detail'))).toBe('DeepSeek · deepseek-chat');
      expect(textOf(rows()[0].querySelector('.default-mark'))).toBe('Default');
      expect(textOf(rows()[0].querySelector('.enabled-state'))).toBe('Enabled: Yes');
      expect(textOf(rows()[1].querySelector('.name'))).toBe('Llama 3');
      expect(textOf(rows()[1].querySelector('.detail'))).toBe('Ollama (local) · meta/llama-3');
      expect(rows()[1].querySelector('.default-mark')).toBeNull();
      expect(textOf(rows()[1].querySelector('.enabled-state'))).toBe('Enabled: No');
      expect(rows()[1].querySelector('.enabled-state')?.getAttribute('title')).toBe('Model switched off');
    });

    it('draws the default as a filled star and any other model as an outline star on a command', async () => {
      await open();

      expect(rows()[0].querySelector('.default-mark svg path')?.getAttribute('fill')).toBe('currentColor');
      expect(rows()[1].querySelector('button.make-default-button svg path')?.getAttribute('fill')).toBe('none');
    });

    it('offers "use as default" for every model except the default one, which is no button', async () => {
      await open();

      expect(buttonOf(rows()[0], 'Use as default')).toBeUndefined();
      expect(rows()[0].querySelector('.default-mark')?.tagName).not.toBe('BUTTON');
      expect(buttonOf(rows()[1], 'Use as default')).toBeDefined();
    });

    it('offers no delete for the default model, which cannot be deleted', async () => {
      await open();

      expect(buttonOf(rows()[0], 'Delete')).toBeUndefined();
      expect(buttonOf(rows()[1], 'Delete')).toBeDefined();
    });

    it('names the model in the tooltip and the accessible name of its icon commands, which have no text', async () => {
      await open();

      const makeDefault = buttonOf(rows()[1], 'Use as default') as HTMLButtonElement;
      const remove = buttonOf(rows()[1], 'Delete') as HTMLButtonElement;
      expect(makeDefault.getAttribute('aria-label')).toBe('Use model "Llama 3" as default');
      expect(makeDefault.getAttribute('title')).toBe('Use model "Llama 3" as default');
      expect(remove.getAttribute('aria-label')).toBe('Delete model "Llama 3"');
      expect(remove.getAttribute('title')).toBe('Delete model "Llama 3"');
      expect(textOf(makeDefault)).toBe('');
      expect(textOf(remove)).toBe('');
    });

    it('says what to do when there is no model', async () => {
      await open([]);

      expect(textOf(host.querySelector('.empty'))).toContain('No model yet');
    });

    it('warns when models exist but none is the default', async () => {
      await open([modelOf({ isDefault: false })]);

      expect(textOf(host.querySelector('.no-default'))).toContain('No model is chosen as the default');
    });

    it('does not warn when a default exists', async () => {
      await open();

      expect(host.querySelector('.no-default')).toBeNull();
    });
  });

  describe('use as default', () => {
    it('sends PUT .../default and reloads the models', async () => {
      await open();

      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/default' }).flush(null, NO_CONTENT);
      flushModels([modelOf({ modelId: 'chat', isDefault: false }), modelOf({ modelId: 'llama', modelName: 'Llama 3', providerId: 'ollama', isDefault: true })]);
      await settle(fixture);

      expect(alertText()).toBe('');
      expect(textOf(rows()[1].querySelector('.default-mark'))).toBe('Default');
      expect(offerAfterAiStep).toHaveBeenCalledTimes(1);
    });

    it('explains in plain words what to check when the model cannot become the default', async () => {
      await open();

      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/default' }).flush(null, { status: 409, statusText: 'Conflict' });
      flushModels();
      await settle(fixture);

      expect(alertText()).toContain('cannot become the default right now');
      expect(alertText()).toContain('provider is switched on, has a key and an allowed address');
      expect(alertText()).toContain('model itself is switched on');
      expect(offerAfterAiStep).not.toHaveBeenCalled();
    });

    it('drops the text of a refusal as soon as the next action starts, also the add dialog', async () => {
      await open();
      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/default' }).flush(null, { status: 409, statusText: 'Conflict' });
      flushModels();
      await settle(fixture);
      expect(alertText()).toContain('cannot become the default right now');
      mockModal(new Promise(() => undefined));

      (host.querySelector('.add-model') as HTMLButtonElement).click();
      await settle(fixture);

      expect(alertText()).toBe('');
    });

    it('sends one request and disables the buttons while it runs', async () => {
      await open();

      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);

      const requests = http.match({ method: 'PUT', url: '/api/llm/models/llama/default' });
      expect(requests.length).toBe(1);
      expect(Array.from(host.querySelectorAll('li.model-row button')).every((button) => (button as HTMLButtonElement).disabled)).toBe(true);
      requests[0].flush(null, NO_CONTENT);
      flushModels();
    });
  });

  describe('delete', () => {
    it('asks first, with the name of the model, and sends nothing before the answer', async () => {
      await open();
      const { modalOpen, configure } = mockModal(new Promise(() => undefined));

      buttonOf(rows()[1], 'Delete')?.click();
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'ai-settings.model.delete-title',
        message: 'The model "Llama 3" is removed from Distill. Nothing changes at the provider.',
        confirmKey: 'ai-settings.model.delete',
      });
      http.expectNone({ method: 'DELETE', url: '/api/llm/models/llama' });
    });

    it('sends nothing when the question is cancelled, and allows the next action', async () => {
      await open();
      mockModal(Promise.reject(new Error('dismissed')));

      buttonOf(rows()[1], 'Delete')?.click();
      await afterClick();

      http.expectNone({ method: 'DELETE', url: '/api/llm/models/llama' });
      expect((buttonOf(rows()[1], 'Delete') as HTMLButtonElement).disabled).toBe(false);
    });

    it('deletes after the confirmation and reloads the models', async () => {
      await open();
      mockModal(Promise.resolve(true));

      buttonOf(rows()[1], 'Delete')?.click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/models/llama' }).flush(null, NO_CONTENT);
      flushModels([MODELS[0]]);
      await settle(fixture);

      expect(rows().length).toBe(1);
      expect(alertText()).toBe('');
    });
  });

  describe('add', () => {
    it('opens the add dialog with the injector of the page', async () => {
      await open();
      const { modalOpen } = mockModal(Promise.resolve(true));

      (host.querySelector('.add-model') as HTMLButtonElement).click();

      expect(modalOpen.mock.calls[0][0]).toBe(ModelAddDialogComponent);
      expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
    });

    it('is a plus icon in the header with a tooltip and an accessible name, no text', async () => {
      await open();

      const add = host.querySelector('.card-head button.add-model') as HTMLButtonElement;
      expect(add.getAttribute('title')).toBe('Add model');
      expect(add.getAttribute('aria-label')).toBe('Add model');
      expect(textOf(add)).toBe('');
      expect(add.querySelector('svg')).not.toBeNull();
    });

    it('is marked as the next step while no model exists but a provider does', async () => {
      await open([]);
      expect(host.querySelector('button.add-model')?.classList.contains('tone-attention')).toBe(true);
    });

    it('is not marked when a model exists', async () => {
      await open();
      expect(host.querySelector('button.add-model')?.classList.contains('tone-attention')).toBe(false);
    });

    it('is not marked without a provider, where it cannot be used', async () => {
      await open([], []);
      expect(host.querySelector('button.add-model')?.classList.contains('tone-attention')).toBe(false);
    });

    it('cannot be used without a provider', async () => {
      await open([], []);

      expect((host.querySelector('.add-model') as HTMLButtonElement).disabled).toBe(true);
    });
  });

  describe('the model switch', () => {
    const switchOf = (row: HTMLElement): HTMLButtonElement => row.querySelector('button.switch-button') as HTMLButtonElement;
    const OTHER_ON = modelOf({ modelId: 'other', modelName: 'Other', apiModelId: 'other-api', isEnabled: true });
    const LIST = [MODELS[0], MODELS[1], OTHER_ON];

    it('is an icon command in every row, named with the action and the model, with no text', async () => {
      await open(LIST);

      const off = switchOf(rows()[1]);
      expect(off.getAttribute('aria-label')).toBe('Switch on model "Llama 3"');
      expect(off.getAttribute('title')).toBe('Switch on model "Llama 3"');
      expect(textOf(off)).toBe('');
      expect(off.querySelector('svg')).not.toBeNull();
      const on = switchOf(rows()[2]);
      expect(on.getAttribute('aria-label')).toBe('Switch off model "Other"');
      expect(on.disabled).toBe(false);
    });

    it('marks a switched-on model as active and a switched-off one as plain, and keeps the state as icon and text', async () => {
      await open(LIST);

      expect(switchOf(rows()[2]).classList.contains('tone-active')).toBe(true);
      expect(switchOf(rows()[1]).classList.contains('tone-active')).toBe(false);
      expect(textOf(rows()[1].querySelector('.enabled-state'))).toBe('Enabled: No');
      expect(textOf(rows()[2].querySelector('.enabled-state'))).toBe('Enabled: Yes');
    });

    it('cannot switch the default model off, says why in its name and tooltip, and sends nothing', async () => {
      await open(LIST);

      const blocked = switchOf(rows()[0]);
      expect(blocked.disabled).toBe(false);
      expect(blocked.getAttribute('aria-disabled')).toBe('true');
      expect(blocked.getAttribute('title')).toBe('The default model "Chat" cannot be switched off. Choose another one as default first.');
      expect(blocked.getAttribute('aria-label')).toBe(blocked.getAttribute('title'));
      blocked.click();
      await settle(fixture);
      http.expectNone({ method: 'PUT', url: '/api/llm/models/chat/enabled' });
    });

    it('can switch a default model that is off on again', async () => {
      await open([modelOf({ modelId: 'chat', isDefault: true, isEnabled: false })]);

      const button = switchOf(rows()[0]);
      expect(button.disabled).toBe(false);
      expect(button.hasAttribute('aria-disabled')).toBe(false);
      expect(button.getAttribute('aria-label')).toBe('Switch on model "Chat"');
    });

    it('switches a model on with PUT .../enabled { isEnabled: true } and reloads the models', async () => {
      await open(LIST);

      switchOf(rows()[1]).click();
      await settle(fixture);
      const request = http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/enabled' });
      expect(request.request.body).toEqual({ isEnabled: true });
      request.flush(null, NO_CONTENT);
      flushModels([MODELS[0], modelOf({ ...MODELS[1], isEnabled: true }), OTHER_ON]);
      await settle(fixture);

      expect(alertText()).toBe('');
      expect(textOf(rows()[1].querySelector('.enabled-state'))).toBe('Enabled: Yes');
      expect(switchOf(rows()[1]).getAttribute('aria-label')).toBe('Switch off model "Llama 3"');
    });

    it('switches a model off with { isEnabled: false }', async () => {
      await open(LIST);

      switchOf(rows()[2]).click();
      await settle(fixture);
      const request = http.expectOne({ method: 'PUT', url: '/api/llm/models/other/enabled' });
      expect(request.request.body).toEqual({ isEnabled: false });
      request.flush(null, NO_CONTENT);
      flushModels(LIST);
    });

    it('says that the model is gone on a 404 and reloads the list', async () => {
      await open(LIST);

      switchOf(rows()[1]).click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/enabled' }).flush(null, { status: 404, statusText: 'Not Found' });
      flushModels([MODELS[0]]);
      await settle(fixture);

      expect(alertText()).toContain('This model no longer exists. The list has been reloaded.');
      expect(rows().length).toBe(1);
    });

    it('maps a 409 to the text that the default model cannot be switched off', async () => {
      await open([modelOf({ modelId: 'chat', isDefault: false })]);

      switchOf(rows()[0]).click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/chat/enabled' }).flush(null, { status: 409, statusText: 'Conflict' });
      flushModels([modelOf({ modelId: 'chat', isDefault: true })]);
      await settle(fixture);

      expect(alertText()).toContain('The default model cannot be switched off');
    });

    it('gives the generic text on a 400', async () => {
      await open(LIST);

      switchOf(rows()[1]).click();
      await settle(fixture);
      http.expectOne({ method: 'PUT', url: '/api/llm/models/llama/enabled' }).flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('That did not work');
    });

    it('sends one request and disables every command of the rows while it runs', async () => {
      await open(LIST);

      switchOf(rows()[1]).click();
      await settle(fixture);
      switchOf(rows()[1]).click();
      await settle(fixture);

      const requests = http.match({ method: 'PUT', url: '/api/llm/models/llama/enabled' });
      expect(requests.length).toBe(1);
      expect(Array.from(host.querySelectorAll('li.model-row button')).every((button) => (button as HTMLButtonElement).disabled)).toBe(true);
      requests[0].flush(null, NO_CONTENT);
      flushModels(LIST);
    });

    it('says in the state tooltip that a model of a switched-off provider is used only when its provider is on', async () => {
      await open([MODELS[0], modelOf({ modelId: 'llama', providerId: 'ollama', isEnabled: true })], [PROVIDERS[0], providerOf({ providerId: 'ollama', isEnabled: false })]);

      expect(rows()[1].querySelector('.enabled-state')?.getAttribute('title')).toBe('Model switched on, but it is only used once its provider is switched on');
      expect(rows()[0].querySelector('.enabled-state')?.getAttribute('title')).toBe('Model switched on');
    });

    it('can switch a model of a switched-off provider on', async () => {
      await open(
        [MODELS[0], modelOf({ modelId: 'llama', providerId: 'ollama', isEnabled: false })],
        [PROVIDERS[0], providerOf({ providerId: 'ollama', isEnabled: false })],
      );

      expect(switchOf(rows()[1]).disabled).toBe(false);
    });
  });

  describe('the model update', () => {
    const SYNC = { method: 'POST', url: '/api/llm/models/sync' } as const;
    const SYNC_LOG = '/api/llm/models/sync-log?limit=20';
    const syncButton = (): HTMLButtonElement => host.querySelector('button.sync-models') as HTMLButtonElement;
    const statusText = (): string => textOf(host.querySelector('.sync-status'));
    const ANSWER = {
      syncedAt: '2026-11-29T10:00:00Z',
      providers: [{ providerId: 'deepseek', newModelsCount: 1, failedModelsCount: 0, deactivatedModelsCount: 0, skipped: null, listIncomplete: false }],
    };
    const flushReloads = (): void => {
      flushModels();
      http.match(SYNC_LOG).forEach((request) => request.flush([]));
    };
    const clickSync = async (): Promise<void> => {
      syncButton().click();
      await settle(fixture);
    };

    it('is an icon-only command in the header with a tooltip and an accessible name, and a hint that it describes', async () => {
      await open();

      expect(syncButton().getAttribute('title')).toBe('Update models');
      expect(syncButton().getAttribute('aria-label')).toBe('Update models');
      expect(textOf(syncButton())).toBe('');
      expect(syncButton().querySelector('svg')).not.toBeNull();
      expect(syncButton().disabled).toBe(false);
      expect(syncButton().getAttribute('aria-busy')).toBe('false');
      const hintId = syncButton().getAttribute('aria-describedby') as string;
      const hint = textOf(host.querySelector(`#${hintId}`));
      expect(hint).toContain('test call that counts against the daily token budget');
      expect(hint).toContain('only models that it created itself and that the provider no longer lists');
      expect(hint).toContain('only when the provider delivered a complete, non-empty list');
      expect(hint).toContain('never the default model');
      expect(hint).toContain('Models that you added or switched on or off by hand are never touched again.');
    });

    it('is off without a provider', async () => {
      await open([], []);

      expect(syncButton().disabled).toBe(true);
    });

    it('says nothing while no update runs', async () => {
      await open();

      expect(statusText()).toBe('');
      expect(host.querySelector('.sync-status')?.getAttribute('role')).toBe('status');
    });

    it('sends one POST without a body, is disabled and busy with a spinner, and says that the providers are asked', async () => {
      await open();
      const before = syncButton().querySelector('svg')?.getAttribute('data-icon');

      await clickSync();

      const request = http.expectOne(SYNC);
      expect(request.request.body).toBeNull();
      expect(syncButton().disabled).toBe(true);
      expect(syncButton().getAttribute('aria-busy')).toBe('true');
      expect(syncButton().querySelector('svg')?.getAttribute('data-icon')).toBe('spinner');
      expect(syncButton().querySelector('svg')?.getAttribute('data-icon')).not.toBe(before);
      expect(statusText()).toBe(
        'Distill is asking the providers. This can take several minutes. Stay on this page; leaving it ends the update.',
      );
      mockModal(new Promise(() => undefined));
      request.flush(ANSWER);
      flushReloads();
    });

    it('sends only one request on a double click', async () => {
      await open();

      syncButton().click();
      syncButton().click();
      await settle(fixture);

      const requests = http.match(SYNC);
      expect(requests.length).toBe(1);
      mockModal(new Promise(() => undefined));
      requests[0].flush(ANSWER);
      flushReloads();
    });

    it('opens the result dialog with the answer, reloads the models and the log, and is free again', async () => {
      await open();
      const { modalOpen, configure } = mockModal(new Promise(() => undefined));
      await clickSync();

      http.expectOne(SYNC).flush(ANSWER);
      http.expectOne('/api/llm/models').flush(MODELS);
      http.expectOne(SYNC_LOG).flush([]);
      await settle(fixture);

      expect(modalOpen.mock.calls[0][0]).toBe(ModelSyncResultDialogComponent);
      expect(modalOpen.mock.calls[0][1]?.injector).toBeDefined();
      expect(configure).toHaveBeenCalledWith(ANSWER);
      expect(syncButton().disabled).toBe(false);
      expect(syncButton().getAttribute('aria-busy')).toBe('false');
      expect(statusText()).toBe('');
      expect(alertText()).toBe('');
    });

    it('puts the focus back on the update command when the result dialog is closed', async () => {
      await open();
      let closeDialog: () => void = () => undefined;
      mockModal(new Promise<void>((resolve) => (closeDialog = resolve)));
      await clickSync();
      http.expectOne(SYNC).flush(ANSWER);
      flushReloads();
      await settle(fixture);
      (document.activeElement as HTMLElement | null)?.blur();

      expect(offerAfterAiStep).not.toHaveBeenCalled();

      closeDialog();
      await afterClick();

      expect(document.activeElement).toBe(syncButton());
      expect(offerAfterAiStep).toHaveBeenCalledTimes(1);
    });

    it('says in words that an update is already running on a 409, with no dialog', async () => {
      await open();
      const { modalOpen } = mockModal(new Promise(() => undefined));
      await clickSync();

      http.expectOne(SYNC).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(alertText()).toBe('A model update is already running.');
      expect(modalOpen).not.toHaveBeenCalled();
      expect(syncButton().disabled).toBe(false);
      http.expectNone('/api/llm/models');
      http.expectNone(SYNC_LOG);
    });

    it('says that Distill does not answer on 0, and gives the generic text on a 500', async () => {
      await open();
      await clickSync();
      http.expectOne(SYNC).error(new ProgressEvent('error'));
      await settle(fixture);
      expect(alertText()).toContain('Distill does not answer');
      flushReloads();

      await clickSync();
      http.expectOne(SYNC).flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      expect(alertText()).toContain('That did not work');
      flushReloads();
    });

    it('says nothing on a 401, because the sign-in page takes over, and opens no dialog', async () => {
      await open();
      const { modalOpen } = mockModal(new Promise(() => undefined));
      await clickSync();

      http.expectOne(SYNC).flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(alertText()).toBe('');
      expect(modalOpen).not.toHaveBeenCalled();
    });

    it('drops the text of an earlier refusal as soon as the next update starts', async () => {
      await open();
      await clickSync();
      http.expectOne(SYNC).flush(null, { status: 409, statusText: 'Conflict' });
      await settle(fixture);
      expect(alertText()).not.toBe('');

      await clickSync();

      expect(alertText()).toBe('');
      mockModal(new Promise(() => undefined));
      http.expectOne(SYNC).flush(ANSWER);
      flushReloads();
    });

    it('opens no dialog and shows nothing when the card ends during the request, and the request is dropped', async () => {
      await open();
      const { modalOpen } = mockModal(new Promise(() => undefined));
      await clickSync();
      const request = http.expectOne(SYNC);

      fixture.destroy();

      expect(request.cancelled).toBe(true);
      expect(modalOpen).not.toHaveBeenCalled();
      http.expectNone('/api/llm/models');
      expect(TestBed.inject(AiSettingsPageService).modelSyncRunning()).toBe(false);
    });
  });
});

describe('ModelsCardComponent with the real dialogs', () => {
  let fixture: ComponentFixture<ModelsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let offerAfterAiStep: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    offerAfterAiStep = vi.fn();
  });

  const open = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ModelsCardComponent],
      providers: [
        provideHttpClient(withInterceptors([sessionExpiredInterceptor])),
        provideHttpClientTesting(),
        provideRouter([]),
        AiSettingsPageService,
        englishTranslation(),
        noAnimationProvider,
        { provide: ChannelSetupGuideService, useValue: { offerAfterAiStep } },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
    TestBed.inject(AiSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush(PROVIDERS);
    http.expectOne('/api/llm/models').flush(MODELS);
    http.expectOne('/api/settings').flush({ noteLanguage: 'de', dailyTokenBudget: 1, tokensUsedToday: 0 });
    fixture = TestBed.createComponent(ModelsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const openAddDialog = async (): Promise<void> => {
    (host.querySelector('.add-model') as HTMLButtonElement).click();
    await renderAll(fixture);
  };
  const sendAdd = async (): Promise<void> => {
    await openAddDialog();
    typeInto(inModal<HTMLInputElement>('#model-add-api-id'), 'deepseek-reasoner');
    typeInto(inModal<HTMLInputElement>('#model-add-name'), 'Reasoner');
    await renderAll(fixture);
    inModal<HTMLButtonElement>('#model-add-submit').click();
    await renderAll(fixture);
  };
  const openDelete = async (): Promise<void> => {
    (host.querySelectorAll('li.model-row')[1].querySelector('button.delete-button') as HTMLButtonElement).click();
    await renderAll(fixture);
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  describe('the add dialog', () => {
    it('is named by its title', async () => {
      await open();
      await openAddDialog();

      expect(modalAccessibleName()).toBe('Add model');
    });

    it('closes with Esc while nothing runs', async () => {
      await open();
      await openAddDialog();

      await pressEscapeInModal(fixture);

      expect(modalIsOpen()).toBe(false);
    });

    it('does not close with Esc while the save runs, and cancel is off', async () => {
      await open();
      await sendAdd();
      const request = http.expectOne({ method: 'POST', url: '/api/llm/models' });

      await pressEscapeInModal(fixture);

      expect(modalIsOpen()).toBe(true);
      expect(inModal<HTMLButtonElement>('#model-add-cancel').disabled).toBe(true);
      request.flush(null, NO_CONTENT);
      http.match('/api/llm/models').forEach((entry) => entry.flush(MODELS));
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(false);
    });

    it('closes when the page ends, also while the save runs', async () => {
      await open();
      await sendAdd();

      fixture.destroy();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
    });

    it('is closed by the session interceptor on a 401 during the save', async () => {
      await open();
      await sendAdd();

      http.expectOne({ method: 'POST', url: '/api/llm/models' }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await renderAll(fixture);

      expect(TestBed.inject(SessionService).state()).toBe('SignedOut');
      expect(modalIsOpen()).toBe(false);
    });
  });

  describe('the result dialog of the model update', () => {
    const ANSWER = {
      syncedAt: '2026-11-29T10:00:00Z',
      providers: [{ providerId: 'deepseek', newModelsCount: 2, failedModelsCount: 1, deactivatedModelsCount: 0, skipped: null, listIncomplete: false }],
    };
    const SYNC_LOG = '/api/llm/models/sync-log?limit=20';
    const runSync = async (answer: object = ANSWER): Promise<void> => {
      (host.querySelector('button.sync-models') as HTMLButtonElement).click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/llm/models/sync' }).flush(answer);
      http.match('/api/llm/models').forEach((request) => request.flush(MODELS));
      http.match(SYNC_LOG).forEach((request) => request.flush([]));
      await renderAll(fixture);
    };

    it('opens after the answer, is named by its title and shows the counts apart', async () => {
      await open();
      await runSync();

      expect(modalIsOpen()).toBe(true);
      expect(modalAccessibleName()).toBe('Result of the model update');
      expect(textOf(inModal('#model-sync-summary'))).toBe('New models switched on: 2. New but switched off: 1. Switched off: 0.');
      expect(textOf(inModal('#model-sync-providers'))).toContain('DeepSeek');
    });

    it('closes with Esc and with its close command, and the focus goes back to the update command', async () => {
      await open();
      await runSync();
      await pressEscapeInModal(fixture);
      expect(modalIsOpen()).toBe(false);
      expect(document.activeElement).toBe(host.querySelector('button.sync-models'));

      await runSync();
      inModal<HTMLButtonElement>('#model-sync-close').click();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
      expect(document.activeElement).toBe(host.querySelector('button.sync-models'));
    });

    it('closes when the page ends', async () => {
      await open();
      await runSync();

      fixture.destroy();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
    });

    it('opens no dialog when the page ends while the request runs, and shows no toast', async () => {
      await open();
      (host.querySelector('button.sync-models') as HTMLButtonElement).click();
      await renderAll(fixture);
      const request = http.expectOne({ method: 'POST', url: '/api/llm/models/sync' });

      fixture.destroy();
      await renderAll(fixture);

      expect(request.cancelled).toBe(true);
      expect(modalIsOpen()).toBe(false);
      expect(TestBed.inject(ToastService).toasts().length).toBe(0);
    });
  });

  describe('the delete question', () => {
    it('is named by its title, closes with Esc and closes when the page ends', async () => {
      await open();
      await openDelete();
      expect(modalAccessibleName()).toBe('Remove the model?');

      await pressEscapeInModal(fixture);
      expect(modalIsOpen()).toBe(false);

      await openDelete();
      fixture.destroy();
      await renderAll(fixture);
      expect(modalIsOpen()).toBe(false);
    });
  });
});
