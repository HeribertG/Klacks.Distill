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

  const budget = (): HTMLInputElement => host.querySelector('#general-budget') as HTMLInputElement;
  const change = async (value = '300000'): Promise<void> => {
    typeInto(budget(), value);
    budget().dispatchEvent(new Event('blur'));
    await settle(fixture);
  };
  const typeWithoutCommit = async (value: string): Promise<void> => {
    budget().value = value;
    budget().dispatchEvent(new Event('input', { bubbles: true }));
    await settle(fixture);
  };
  const leaveField = async (): Promise<void> => {
    budget().dispatchEvent(new Event('blur'));
    await settle(fixture);
  };
  const pressEnter = async (): Promise<void> => {
    budget().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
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
    it('shows the stored budget and today\'s use with grouped digits', async () => {
      await open();

      expect(budget().value).toBe('250000');
      expect(textOf(host.querySelector('.used-today'))).toBe('Used today: 1,200 of 250,000 tokens');
    });

    it('has no field for the note language: it follows the language of the profile', async () => {
      await open();

      expect(host.querySelector('#general-language')).toBeNull();
      expect(host.querySelector('datalist')).toBeNull();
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
      const details = textOf(host.querySelector('#general-budget-details'));
      expect(budget().getAttribute('aria-describedby')).toContain('general-budget-hint general-budget-details');
      expect(hint).toContain('When the limit is reached, the messages wait until the next day');
      expect(details).toContain('The number 0 means: Distill makes no AI call at all');
      expect(details).toContain('All messages in the mode "Summarise with AI" count together');
      expect(details).toContain('notes in the mode "Only notify" are still written');
      expect(details).toContain('There is no "unlimited"; use the maximum 100,000,000');
    });

    it('shows only its title while the settings are not loaded: no field', async () => {
      await open(null);

      expect(textOf(host.querySelector('h3'))).toBe('General');
      expect(host.querySelector('input')).toBeNull();
    });

    it('has no save button and is no form: the entry is saved by committing it', async () => {
      await open();

      expect(host.querySelector('button:not(.explanation-toggle):not(.explanation-speak):not(.explain-ask)')).toBeNull();
      expect(host.querySelector('[type="submit"]')).toBeNull();
      expect(host.querySelector('form')).toBeNull();
      expect(host.querySelector('#general-save')).toBeNull();
    });
  });

  describe('the greeting at the start', () => {
    const select = (): HTMLSelectElement => host.querySelector('#general-greeting') as HTMLSelectElement;
    const choose = async (value: string): Promise<void> => {
      select().value = value;
      select().dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);
    };

    it('offers the three choices with a label and a hint that says what the model gets, and shows the stored one', async () => {
      await open(settingsOf({ startGreeting: 'TemplateOnly' }));

      expect(Array.from(select().options).map((option) => [option.value, option.textContent?.trim()])).toEqual([
        ['Model', 'Written by the AI model'],
        ['TemplateOnly', 'Fixed text only'],
        ['Off', 'Off'],
      ]);
      expect(select().value).toBe('TemplateOnly');
      expect(textOf(host.querySelector('label[for="general-greeting"]'))).toBe('Greeting at start');
      expect(select().getAttribute('aria-describedby')).toContain('general-greeting-hint');
      expect(textOf(host.querySelector('#general-greeting-hint'))).toContain('only numbers, the time of day and the language, never names or note texts');
    });

    it('saves the moment another option is chosen, with the stored language and the stored budget, and shows a toast', async () => {
      await open();
      const toast = vi.spyOn(TestBed.inject(ToastService), 'showSuccess');

      await choose('Off');
      const request = putRequest();
      expect(request.request.body).toEqual({ noteLanguage: 'de', dailyTokenBudget: 250000, startGreeting: 'Off' });
      request.flush(null, NO_CONTENT);
      http.expectOne('/api/settings').flush(settingsOf({ startGreeting: 'Off' }));
      await settle(fixture);

      expect(toast).toHaveBeenCalledWith('Saved.');
      expect(select().value).toBe('Off');
    });

    it('sends the stored budget, not a half-typed one, and asks no question for a budget of 0 that is only typed', async () => {
      await open();
      await typeWithoutCommit('0');

      await choose('TemplateOnly');

      expect(putRequest().request.body).toEqual({ noteLanguage: 'de', dailyTokenBudget: 250000, startGreeting: 'TemplateOnly' });
    });

    it('does not save when the stored option is chosen again', async () => {
      await open();

      await choose('Model');

      http.expectNone({ method: 'PUT', url: '/api/settings' });
    });

    it('goes back to the stored option and shows the error when the save fails', async () => {
      await open();

      await choose('Off');
      putRequest().flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);

      expect(select().value).toBe('Model');
      expect(alertText()).not.toBe('');
      expect(select().disabled).toBe(false);
    });

    it('is switched off while a save runs, so one save runs at a time', async () => {
      await open();

      await choose('Off');

      expect(select().disabled).toBe(true);
      putRequest().flush(null, NO_CONTENT);
      http.expectOne('/api/settings').flush(settingsOf({ startGreeting: 'Off' }));
    });

    it('does not change the greeting when the budget is saved', async () => {
      await open(settingsOf({ startGreeting: 'Off' }));

      await change('300000');

      expect(putRequest().request.body).toEqual({ noteLanguage: 'de', dailyTokenBudget: 300000 });
    });
  });

  describe('warning about 0', () => {
    it('is not shown for a normal budget', async () => {
      await open();
      expect(host.querySelector('.zero-warning')).toBeNull();
    });

    it('appears as soon as 0 is typed, before anything is committed', async () => {
      await open();

      await typeWithoutCommit('0');

      expect(textOf(host.querySelector('.zero-warning'))).toContain('with 0 Distill makes no AI call at all');
    });
  });

  describe('when the entry is saved', () => {
    it('sends nothing per keystroke or arrow-key step: an input event alone does not save', async () => {
      await open();

      await typeWithoutCommit('3');
      await typeWithoutCommit('30');
      await typeWithoutCommit('300000');
      await typeWithoutCommit('0');
      await typeWithoutCommit('1');

      http.expectNone({ method: 'PUT', url: '/api/settings' });
    });

    it('does not save on a change event alone (spinner or arrow step)', async () => {
      await open();

      typeInto(budget(), '300000');
      await settle(fixture);

      http.expectNone({ method: 'PUT', url: '/api/settings' });
    });

    it('saves when the field is left', async () => {
      await open();
      await typeWithoutCommit('300000');

      await leaveField();

      const request = putRequest();
      expect(request.request.body).toEqual({ noteLanguage: 'de', dailyTokenBudget: 300000 });
      request.flush(null, NO_CONTENT);
      http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ dailyTokenBudget: 300000 }));
    });

    it('saves when Enter is pressed, and the blur that follows sends nothing more', async () => {
      await open();
      await typeWithoutCommit('300000');

      await pressEnter();
      await leaveField();

      const requests = http.match({ method: 'PUT', url: '/api/settings' });
      expect(requests.length).toBe(1);
      expect(requests[0].request.body).toEqual({ noteLanguage: 'de', dailyTokenBudget: 300000 });
      requests[0].flush(null, NO_CONTENT);
      http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ dailyTokenBudget: 300000 }));
    });

    it('sends nothing when the committed entry equals the stored budget', async () => {
      await open();

      await leaveField();
      await change('250000');

      http.expectNone({ method: 'PUT', url: '/api/settings' });
    });
  });

  describe('checks before sending', () => {
    it('refuses a cleared budget (null), and does not turn it into 0', async () => {
      await open();

      await change('');

      http.expectNone({ method: 'PUT', url: '/api/settings' });
      expect(alertText()).toContain('The daily limit is a whole number from 0 to 100,000,000');
    });

    it.each(['1.5', '-1', '100000001'])('refuses the budget %s and keeps what was typed', async (value) => {
      await open();

      await change(value);

      http.expectNone({ method: 'PUT', url: '/api/settings' });
      expect(alertText()).toContain('The daily limit is a whole number');
      expect(budget().value).toBe(value);
    });

    it('removes the error text as soon as the entry is corrected', async () => {
      await open();
      await change('');
      expect(alertText()).not.toBe('');

      await typeWithoutCommit('5');

      expect(alertText()).toBe('');
    });
  });

  describe('saving', () => {
    it('sends the stored note language unchanged with the budget, shows a toast and reloads', async () => {
      await open(settingsOf({ noteLanguage: 'en-GB' }));

      await change('500000');
      const request = putRequest();
      expect(request.request.body).toEqual({ noteLanguage: 'en-GB', dailyTokenBudget: 500000 });
      request.flush(null, NO_CONTENT);
      http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ noteLanguage: 'en-GB', dailyTokenBudget: 500000 }));
      await settle(fixture);

      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Saved.']);
      expect(budget().value).toBe('500000');
    });

    it('makes the field read-only while the save runs and sends nothing for a second commit', async () => {
      await open();

      await change();
      expect(budget().readOnly).toBe(true);
      await leaveField();

      const requests = http.match({ method: 'PUT', url: '/api/settings' });
      expect(requests.length).toBe(1);
      requests[0].flush(null, NO_CONTENT);
      http.expectOne('/api/settings').flush(settingsOf({ dailyTokenBudget: 300000 }));
      await settle(fixture);
      expect(budget().readOnly).toBe(false);
    });

    it('shows the refusal of the API in words, keeps the typed value and sends no toast', async () => {
      await open();

      await change();
      putRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('Distill does not accept this setting');
      expect(budget().value).toBe('300000');
      expect(budget().readOnly).toBe(false);
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });

    it('says that Distill does not answer when the API is unreachable, and keeps the typed value', async () => {
      await open();

      await change();
      putRequest().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('Distill does not answer');
      expect(budget().value).toBe('300000');
    });

    it('removes the error of a failed save as soon as the entry is typed again, also back to the stored value', async () => {
      await open();
      await change();
      putRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);
      expect(alertText()).toContain('Distill does not accept this setting');

      await typeWithoutCommit('250000');

      expect(alertText()).toBe('');
      await leaveField();
      http.expectNone({ method: 'PUT', url: '/api/settings' });
    });

    it('marks the field as busy while the save runs', async () => {
      await open();
      expect(budget().getAttribute('aria-busy')).toBe('false');

      await change();
      expect(budget().getAttribute('aria-busy')).toBe('true');
      putRequest().flush(null, NO_CONTENT);
      http.expectOne('/api/settings').flush(settingsOf({ dailyTokenBudget: 300000 }));
      await settle(fixture);

      expect(budget().getAttribute('aria-busy')).toBe('false');
    });

    it('saves again after a failed save when the entry is committed anew', async () => {
      await open();
      await change();
      putRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      await change('400000');

      expect(alertText()).toBe('');
      const request = putRequest();
      expect(request.request.body).toEqual({ noteLanguage: 'de', dailyTokenBudget: 400000 });
      request.flush(null, NO_CONTENT);
      http.expectOne('/api/settings').flush(settingsOf({ dailyTokenBudget: 400000 }));
    });
  });

  describe('a daily limit of 0', () => {
    it('is not mistaken for an empty field: it asks first, in plain words', async () => {
      await open();
      const { modalOpen, configure } = mockConfirm(new Promise(() => undefined));

      await change('0');

      expect(modalOpen.mock.calls[0][0]).toBe(ConfirmDialogComponent);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'ai-settings.general.budget-confirm-title',
        message: expect.stringContaining('With 0 Distill stops calling the AI altogether'),
        confirmKey: 'ai-settings.general.budget-confirm-yes',
      });
      http.expectNone({ method: 'PUT', url: '/api/settings' });
      expect(alertText()).toBe('');
    });

    it('sends nothing when the question is cancelled, puts the stored budget back and frees the field', async () => {
      await open();
      mockConfirm(Promise.reject(new Error('dismissed')));

      await change('0');
      await answerConfirm();

      http.expectNone({ method: 'PUT', url: '/api/settings' });
      expect(budget().value).toBe('250000');
      expect(budget().readOnly).toBe(false);
      expect(host.querySelector('.zero-warning')).toBeNull();
    });

    it('sends 0 after the confirmation', async () => {
      await open();
      mockConfirm(Promise.resolve(true));

      await change('0');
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
    const field = host.querySelector('#general-budget') as HTMLInputElement;
    typeInto(field, '0');
    field.dispatchEvent(new Event('blur'));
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
