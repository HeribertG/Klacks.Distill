// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { LlmModel } from '../../../../domain/models/llm/llm-model.interface';
import { LlmProvider } from '../../../../domain/models/llm/llm-provider.interface';
import { modelOf, providerOf } from '../../../../testing/ai-settings.testing';
import { settle, textOf } from '../../../../testing/dom.testing';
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

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('tbody tr'));
  const cells = (row: HTMLElement): string[] => Array.from(row.querySelectorAll('td')).map((cell) => textOf(cell));
  const buttonOf = (row: HTMLElement, label: string): HTMLButtonElement | undefined =>
    Array.from(row.querySelectorAll('button')).find((button) => textOf(button) === label);
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));
  const mockModal = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result } as unknown as NgbModalRef);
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
    it('shows name, model at the provider, provider, default and enabled state', async () => {
      await open();

      expect(Array.from(host.querySelectorAll('thead th')).map((header) => textOf(header))).toEqual([
        'Name',
        'Model at the provider',
        'Provider',
        'Default',
        'Enabled',
        '',
      ]);
      expect(cells(rows()[0]).slice(0, 5)).toEqual(['Chat', 'deepseek-chat', 'DeepSeek', 'Default', 'Yes']);
      expect(cells(rows()[1]).slice(0, 5)).toEqual(['Llama 3', 'meta/llama-3', 'Ollama (local)', '', 'No']);
    });

    it('offers "use as default" for every model except the default one', async () => {
      await open();

      expect(buttonOf(rows()[0], 'Use as default')).toBeUndefined();
      expect(buttonOf(rows()[1], 'Use as default')).toBeDefined();
    });

    it('names the model in the labels of its buttons', async () => {
      await open();

      expect(buttonOf(rows()[1], 'Use as default')?.getAttribute('aria-label')).toBe('Use model "Llama 3" as default');
      expect(buttonOf(rows()[1], 'Delete')?.getAttribute('aria-label')).toBe('Delete model "Llama 3"');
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
      expect(cells(rows()[1])[3]).toBe('Default');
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

    it('sends one request and disables the buttons while it runs', async () => {
      await open();

      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);
      buttonOf(rows()[1], 'Use as default')?.click();
      await settle(fixture);

      const requests = http.match({ method: 'PUT', url: '/api/llm/models/llama/default' });
      expect(requests.length).toBe(1);
      expect(Array.from(host.querySelectorAll('tbody button')).every((button) => (button as HTMLButtonElement).disabled)).toBe(true);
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

    it('explains a 409 as "this is the default model, choose another default first"', async () => {
      await open();
      mockModal(Promise.resolve(true));

      buttonOf(rows()[0], 'Delete')?.click();
      await afterClick();
      http.expectOne({ method: 'DELETE', url: '/api/llm/models/chat' }).flush(null, { status: 409, statusText: 'Conflict' });
      flushModels();
      await settle(fixture);

      expect(alertText()).toContain('This is the default model. Choose another one as default first');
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

    it('cannot be used without a provider', async () => {
      await open([], []);

      expect((host.querySelector('.add-model') as HTMLButtonElement).disabled).toBe(true);
    });
  });
});
