// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { sessionExpiredInterceptor } from '../../../../application/session/session-expired.interceptor';
import { SessionService } from '../../../../application/session/session.service';
import { inModal, modalAccessibleName, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../../testing/real-modal.testing';
import { LlmModel } from '../../../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../../../domain/models/llm/llm-provider.interface';
import { modelOf, providerOf } from '../../../../testing/ai-settings.testing';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { ModelAddDialogComponent } from './model-add-dialog/model-add-dialog.component';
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

  const open = async (models: readonly LlmModel[] = MODELS, providers: readonly LlmProvider[] = PROVIDERS): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ModelsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), AiSettingsPageService, englishTranslation()],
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

    it('cannot be used without a provider', async () => {
      await open([], []);

      expect((host.querySelector('.add-model') as HTMLButtonElement).disabled).toBe(true);
    });
  });
});

describe('ModelsCardComponent with the real dialogs', () => {
  let fixture: ComponentFixture<ModelsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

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
