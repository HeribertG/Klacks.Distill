// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { AiSettingsPageService } from '../../../../application/ai-settings/ai-settings-page.service';
import { DistillSettings } from '../../../../domain/models/settings/distill-settings.interface';
import { settingsOf } from '../../../../testing/ai-settings.testing';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { modalAccessibleName, modalIsOpen, noAnimationProvider, pressEscapeInModal, renderAll } from '../../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { ToastService } from '../../../toast/toast.service';
import { GeneralSettingsCardComponent } from './general-settings-card.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('GeneralSettingsCardComponent', () => {
  let fixture: ComponentFixture<GeneralSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (settings: DistillSettings | null = settingsOf()): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [GeneralSettingsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), AiSettingsPageService, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(AiSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush([]);
    http.expectOne('/api/llm/models').flush([]);
    const request = http.expectOne('/api/settings');
    if (settings === null) {
      request.flush(null, { status: 500, statusText: 'Server Error' });
    } else {
      request.flush(settings);
    }
    fixture = TestBed.createComponent(GeneralSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const language = (): HTMLInputElement => host.querySelector('#general-language') as HTMLInputElement;
  const budget = (): HTMLInputElement => host.querySelector('#general-budget') as HTMLInputElement;
  const change = async (value = '300000'): Promise<void> => {
    typeInto(budget(), value);
    await settle(fixture);
  };
  const save = async (): Promise<void> => {
    (host.querySelector('#general-save') as HTMLButtonElement).click();
    await settle(fixture);
  };
  const alertText = (): string => textOf(host.querySelector('[role="alert"]'));
  const putRequest = (): TestRequest => http.expectOne({ method: 'PUT', url: '/api/settings' });
  const mockConfirm = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { modalOpen, configure };
  };
  const answerConfirm = async (): Promise<void> => {
    await settle(fixture);
    await Promise.resolve();
    await settle(fixture);
  };

  afterEach(() => http.verify());

  describe('the form', () => {
    it('shows the stored language and budget and today\'s use with grouped digits', async () => {
      await open();

      expect(language().value).toBe('de');
      expect(budget().value).toBe('250000');
      expect(textOf(host.querySelector('.used-today'))).toBe('Used today: 1,200 of 250,000 tokens');
    });

    it('offers de, en, fr, it and es as suggestions and still allows another code', async () => {
      await open();

      const options = Array.from(host.querySelectorAll('datalist option')).map((option) => option.getAttribute('value'));
      expect(options).toEqual(['de', 'en', 'fr', 'it', 'es']);
      expect(language().getAttribute('list')).toBe('general-language-suggestions');
      expect(language().getAttribute('maxlength')).toBe('10');
    });

    it('makes the budget a required number field with the range of the API', async () => {
      await open();

      expect(budget().type).toBe('number');
      expect(budget().min).toBe('0');
      expect(budget().max).toBe('100000000');
      expect(budget().required).toBe(true);
      expect(budget().getAttribute('aria-required')).toBe('true');
    });

    it('says next to the budget that 0 means no AI call at all and that there is no "unlimited"', async () => {
      await open();

      const hint = textOf(host.querySelector('#general-budget-hint'));
      expect(budget().getAttribute('aria-describedby')).toContain('general-budget-hint');
      expect(hint).toContain('The number 0 means: Distill makes no AI call at all');
      expect(hint).toContain('mails and Slack messages in the mode "Summarise with AI" count together');
      expect(hint).toContain('all these messages wait; notes without AI (Slack accounts in the mode "Only notify") are still written');
      expect(hint).toContain('There is no "unlimited"; use the maximum 100,000,000');
      expect(hint).toContain('the field must not be empty');
    });

    it('explains the language and what the note language does', async () => {
      await open();

      expect(textOf(host.querySelector('#general-language-hint'))).toContain('whatever the language of the mail or Slack message');
    });

    it('shows only its title while the settings are not loaded: no field and no save icon', async () => {
      await open(null);

      expect(textOf(host.querySelector('h3'))).toBe('General');
      expect(host.querySelector('input')).toBeNull();
      expect(host.querySelector('#general-save')).toBeNull();
    });
  });

  describe('the save icon', () => {
    const saveButton = (): HTMLButtonElement => host.querySelector('#general-save') as HTMLButtonElement;

    it('is a submit icon in the header with a tooltip and an accessible name, and no text', async () => {
      await open();

      expect(saveButton().type).toBe('submit');
      expect(saveButton().getAttribute('title')).toBe('Save');
      expect(saveButton().getAttribute('aria-label')).toBe('Save');
      expect(textOf(saveButton())).toBe('');
      expect(host.querySelector('.card-head')?.contains(saveButton())).toBe(true);
    });

    it('is off while nothing differs from the stored settings, on after a change, off again when changed back', async () => {
      await open();
      expect(saveButton().disabled).toBe(true);

      typeInto(language(), 'en');
      await settle(fixture);
      expect(saveButton().disabled).toBe(false);

      typeInto(language(), 'de');
      await settle(fixture);
      expect(saveButton().disabled).toBe(true);

      await change();
      expect(saveButton().disabled).toBe(false);
    });

    it('is off again after a successful save, when the reloaded settings equal the entry', async () => {
      await open();
      await change();

      await save();
      putRequest().flush(null, NO_CONTENT);
      http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ dailyTokenBudget: 300000 }));
      await settle(fixture);

      expect(saveButton().disabled).toBe(true);
    });
  });

  describe('warning about 0', () => {
    it('is not shown for a normal budget', async () => {
      await open();
      expect(host.querySelector('.zero-warning')).toBeNull();
    });

    it('appears as soon as 0 is typed', async () => {
      await open();

      typeInto(budget(), '0');
      await settle(fixture);

      expect(textOf(host.querySelector('.zero-warning'))).toContain('with 0 Distill makes no AI call at all');
    });
  });

  describe('checks before sending', () => {
    it.each(['de_CH', 'deutsch', 'd', 'en-', ''])('refuses the language "%s"', async (code) => {
      await open();
      typeInto(language(), code);
      await settle(fixture);

      await save();

      http.expectNone('/api/settings');
      expect(alertText()).toContain('Enter a language code');
    });

    it('refuses a cleared budget (null), and does not turn it into 0', async () => {
      await open();
      typeInto(budget(), '');
      await settle(fixture);

      await save();

      http.expectNone({ method: 'PUT', url: '/api/settings' });
      expect(alertText()).toContain('The daily limit is a whole number from 0 to 100,000,000');
    });

    it.each(['1.5', '-1', '100000001'])('refuses the budget %s', async (value) => {
      await open();
      typeInto(budget(), value);
      await settle(fixture);

      await save();

      http.expectNone({ method: 'PUT', url: '/api/settings' });
      expect(alertText()).toContain('The daily limit is a whole number');
    });

    it('removes the error text as soon as the entry is corrected', async () => {
      await open();
      typeInto(budget(), '');
      await settle(fixture);
      await save();
      expect(alertText()).not.toBe('');

      typeInto(budget(), '5');
      await settle(fixture);

      expect(alertText()).toBe('');
    });
  });

  describe('saving', () => {
    it('sends the trimmed language and the budget, shows a toast and reloads', async () => {
      await open();
      typeInto(language(), ' en-GB ');
      typeInto(budget(), '500000');
      await settle(fixture);

      await save();
      const request = putRequest();
      expect(request.request.body).toEqual({ noteLanguage: 'en-GB', dailyTokenBudget: 500000 });
      request.flush(null, NO_CONTENT);
      http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ noteLanguage: 'en-GB', dailyTokenBudget: 500000 }));
      await settle(fixture);

      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Saved.']);
      expect(budget().value).toBe('500000');
    });

    it('sends only one request when the button is pressed twice', async () => {
      await open();
      await change();

      await save();
      await save();

      const requests = http.match({ method: 'PUT', url: '/api/settings' });
      expect(requests.length).toBe(1);
      expect((host.querySelector('#general-save') as HTMLButtonElement).disabled).toBe(true);
      requests[0].flush(null, NO_CONTENT);
      http.expectOne('/api/settings').flush(settingsOf());
    });

    it('shows the refusal of the API inline and sends no toast', async () => {
      await open();
      await change();

      await save();
      putRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('Distill does not accept this setting');
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });

    it('says that Distill does not answer when the API is unreachable', async () => {
      await open();
      await change();

      await save();
      putRequest().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('Distill does not answer');
    });
  });

  describe('a daily limit of 0', () => {
    it('is not mistaken for an empty field: it asks first, in plain words', async () => {
      await open();
      const { modalOpen, configure } = mockConfirm(new Promise(() => undefined));
      typeInto(budget(), '0');
      await settle(fixture);

      await save();

      expect(modalOpen.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'ai-settings.general.budget-confirm-title',
        message: expect.stringContaining('With 0 Distill stops calling the AI altogether'),
        confirmKey: 'ai-settings.general.budget-confirm-yes',
      });
      http.expectNone({ method: 'PUT', url: '/api/settings' });
      expect(alertText()).toBe('');
    });

    it('sends nothing when the question is cancelled, and the button works again', async () => {
      await open();
      mockConfirm(Promise.reject(new Error('dismissed')));
      typeInto(budget(), '0');
      await settle(fixture);

      await save();
      await answerConfirm();

      http.expectNone({ method: 'PUT', url: '/api/settings' });
      expect((host.querySelector('#general-save') as HTMLButtonElement).disabled).toBe(false);
    });

    it('sends 0 after the confirmation', async () => {
      await open();
      mockConfirm(Promise.resolve(true));
      typeInto(budget(), '0');
      await settle(fixture);

      await save();
      await answerConfirm();
      const request = putRequest();
      expect(request.request.body).toEqual({ noteLanguage: 'de', dailyTokenBudget: 0 });
      request.flush(null, NO_CONTENT);
      http.expectOne('/api/settings').flush(settingsOf({ dailyTokenBudget: 0 }));
    });

    it('does not ask for any other budget', async () => {
      await open();
      const { modalOpen } = mockConfirm(Promise.resolve(true));
      await change('500');

      await save();

      expect(modalOpen).not.toHaveBeenCalled();
      putRequest().flush(null, NO_CONTENT);
      http.expectOne('/api/settings').flush(settingsOf());
    });
  });
});

describe('GeneralSettingsCardComponent with the real question', () => {
  let fixture: ComponentFixture<GeneralSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const askZero = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [GeneralSettingsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), AiSettingsPageService, englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    TestBed.inject(AiSettingsPageService).load();
    http.expectOne('/api/llm/providers').flush([]);
    http.expectOne('/api/llm/models').flush([]);
    http.expectOne('/api/settings').flush(settingsOf());
    fixture = TestBed.createComponent(GeneralSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    typeInto(host.querySelector('#general-budget') as HTMLInputElement, '0');
    await settle(fixture);
    (host.querySelector('#general-save') as HTMLButtonElement).click();
    await renderAll(fixture);
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify();
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('asks the budget question in a dialog named by its title, which Esc closes without saving', async () => {
    await askZero();

    expect(modalAccessibleName()).toBe('Save the daily limit 0?');
    await pressEscapeInModal(fixture);

    expect(modalIsOpen()).toBe(false);
    http.expectNone({ method: 'PUT', url: '/api/settings' });
  });

  it('closes the question when the page ends', async () => {
    await askZero();

    fixture.destroy();
    await renderAll(fixture);

    expect(modalIsOpen()).toBe(false);
  });
});
