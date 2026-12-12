// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SpeechSettings } from '../../../domain/models/speech/speech-settings.interface';
import { SpeechStatus } from '../../../domain/models/speech/speech-status.interface';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { SpeechSettingsCardComponent } from './speech-settings-card.component';

const SETTINGS_URL = '/api/speech/settings';
const STATUS_URL = '/api/speech/status';
const LOCAL: SpeechSettings = {
  engine: 'LocalStt',
  spokenReplies: true,
  replyVoice: 'supertonic:F1',
  aiCorrection: true,
  cleanup: false,
  cleanupService: 'Ready',
  cleanupOftenSlow: false,
};
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const READY: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null };

describe('SpeechSettingsCardComponent', () => {
  let fixture: ComponentFixture<SpeechSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (settings: SpeechSettings | null = LOCAL, status: SpeechStatus = READY): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [SpeechSettingsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SpeechSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    if (settings === null) {
      http.expectOne(SETTINGS_URL).flush(null, { status: 500, statusText: 'x' });
    } else {
      http.expectOne(SETTINGS_URL).flush(settings);
    }
    http.expectOne(STATUS_URL).flush(status);
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const engine = (): HTMLSelectElement => field<HTMLSelectElement>('speech-engine');
  const errorText = (): string => textOf(field('speech-error'));
  const put = (): TestRequest => http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'PUT');

  const chooseEngine = async (value: string): Promise<void> => {
    typeInto(engine(), value);
    await settle(fixture);
  };

  const answerSave = async (request: TestRequest, init: { status: number; statusText: string }, body: object | null = null): Promise<void> => {
    request.flush(body, init);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('the card', () => {
    it('has the title, one sentence on privacy and no cloud or browser engine', async () => {
      await create();

      expect(textOf(host.querySelector('h3#speech-title'))).toBe('Speech recognition');
      expect(textOf(field('speech-privacy'))).toBe(
        'Distill sends a recording only to Klacks.Stt on this computer. The Distill start script starts Klacks.Stt and tells Distill where it runs: you never enter an address or a key. Klacks.Stt is not part of Distill and has to be installed once separately. No cloud service is offered. Changes are saved at once.',
      );
      const options = Array.from(engine().options);
      expect(options.map((option) => [option.value, textOf(option)])).toEqual([
        ['None', 'None'],
        ['LocalStt', 'Local (Klacks.Stt)'],
      ]);
      expect(engine().value).toBe('LocalStt');
    });

    it('has no form, no save button, no address and no key field', async () => {
      await create();

      expect(host.querySelector('form')).toBeNull();
      expect(host.querySelector('button[type="submit"]')).toBeNull();
      expect(field('speech-save')).toBeNull();
      expect(field('speech-address')).toBeNull();
      expect(field('speech-key')).toBeNull();
      expect(host.querySelector('input[type="url"], input[type="password"], app-password-input')).toBeNull();
    });

    it('shows the engine "None" when it is stored', async () => {
      await create({ ...LOCAL, engine: 'None' });

      expect(engine().value).toBe('None');
    });

    it('the command to ask again is an icon with a tooltip and an accessible name', async () => {
      await create();

      const button = field<HTMLButtonElement>('speech-status-refresh');
      expect(button.getAttribute('aria-label')).toBe('Check again');
      expect(button.getAttribute('title')).toBe('Check again');
      expect(button.querySelector('fa-icon')).not.toBeNull();
      expect(textOf(button)).toBe('');
    });
  });

  describe('the state of Klacks.Stt', () => {
    it.each([
      [{ engine: 'LocalStt', ready: true, reason: null }, 'Klacks.Stt answers.'],
      [{ engine: 'None', ready: false, reason: 'NotConfigured' }, 'Speech recognition is switched off.'],
      [
        { engine: 'LocalStt', ready: false, reason: 'Unreachable' },
        'Speech recognition on this computer is not running. Start Distill with its start script, which starts it too.',
      ],
      [{ engine: 'LocalStt', ready: false, reason: 'Refused' }, 'Klacks.Stt refused the request.'],
    ])('shows an icon and the text for the status %j', async (status, text) => {
      await create(LOCAL, status as SpeechStatus);

      expect(textOf(field('speech-status'))).toBe(text);
      expect(field('speech-status').querySelector('fa-icon')).not.toBeNull();
    });

    it('never shows an address', async () => {
      await create(LOCAL, { engine: 'LocalStt', ready: false, reason: 'Unreachable' });

      expect(host.textContent ?? '').not.toMatch(/https?:\/\/|127\.0\.0\.1|localhost/);
    });

    it('asks only the status again with the refresh icon, with a live region', async () => {
      await create();
      expect(field('speech-status').getAttribute('role')).toBe('status');

      field<HTMLButtonElement>('speech-status-refresh').click();
      await settle(fixture);

      expect(textOf(field('speech-status'))).toBe('Loading …');
      http.expectNone(SETTINGS_URL);
      http.expectOne(STATUS_URL).flush({ engine: 'LocalStt', ready: false, reason: 'Unreachable' });
      await settle(fixture);
      expect(textOf(field('speech-status'))).toContain('is not running');
    });

    it('names a failed status request', async () => {
      await create();

      field<HTMLButtonElement>('speech-status-refresh').click();
      http.expectOne(STATUS_URL).error(new ProgressEvent('error'));
      await settle(fixture);

      expect(textOf(field('speech-status'))).toContain('Distill does not answer');
    });
  });

  describe('when the settings do not load', () => {
    it('shows the error with an icon command to load again, and no engine', async () => {
      await create(null);

      expect(textOf(field('speech-load-error'))).toBe('That did not work. Please try again.');
      expect(field('speech-engine')).toBeNull();
      expect(field<HTMLButtonElement>('speech-reload').getAttribute('aria-label')).toBe('Load again');

      field<HTMLButtonElement>('speech-reload').click();
      http.expectOne(SETTINGS_URL).flush(LOCAL);
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(field('speech-load-error')).toBeNull();
      expect(field('speech-engine')).not.toBeNull();
    });
  });

  describe('autosave of the engine', () => {
    it('saves the engine as soon as it is chosen, busy while it runs, then shows a toast and loads the settings and the state again', async () => {
      await create();

      await chooseEngine('None');

      const request = put();
      expect(request.request.body).toEqual({ engine: 'None' });
      expect(engine().disabled).toBe(true);
      expect(engine().getAttribute('aria-busy')).toBe('true');

      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, engine: 'None' });
      http.expectOne(STATUS_URL).flush({ engine: 'None', ready: false, reason: 'NotConfigured' });
      await settle(fixture);

      expect(engine().disabled).toBe(false);
      expect(engine().getAttribute('aria-busy')).toBe('false');
      expect(engine().value).toBe('None');
      expect(errorText()).toBe('');
      expect(TestBed.inject(ToastService).toasts().length).toBe(1);
    });

    it('sends nothing when the stored engine is chosen again', async () => {
      await create();

      await chooseEngine('LocalStt');

      http.expectNone((request) => request.method === 'PUT');
    });
  });

  describe('a refused save', () => {
    const problem = (name: string): object => ({ errors: { [name]: ['The input was not valid.'] } });
    const refuse = async (status: number, body: object | null = null): Promise<void> => {
      await create();
      await chooseEngine('None');
      await answerSave(put(), { status, statusText: 'x' }, body);
    };

    it.each([
      ['Engine', 'Distill does not accept this engine. Choose it again.'],
      ['$.engine', 'Distill does not accept this engine. Choose it again.'],
      ['Other', 'Distill does not accept this entry. Choose it again.'],
    ])('names the text of the 400 field %s', async (name, text) => {
      await refuse(400, problem(name));

      expect(errorText()).toBe(text);
    });

    it('names a body that is too large', async () => {
      await refuse(413);

      expect(errorText()).toBe('The entries are too large.');
    });

    it('uses the generic text for another status', async () => {
      await refuse(500);

      expect(errorText()).toBe('That did not work. Please try again.');
    });

    it('says "Distill does not answer" when the API is not reachable', async () => {
      await create();
      await chooseEngine('None');

      put().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(errorText()).toContain('Distill does not answer');
    });

    it('says nothing for a 401 and shows no toast', async () => {
      await refuse(401);

      expect(errorText()).toBe('');
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });

    it('puts the stored engine back, loads nothing again, and a later save clears the text', async () => {
      await refuse(500);

      expect(engine().value).toBe('LocalStt');
      expect(engine().disabled).toBe(false);
      http.expectNone(SETTINGS_URL);
      http.expectNone(STATUS_URL);

      await chooseEngine('None');
      await answerSave(put(), NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, engine: 'None' });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(errorText()).toBe('');
    });
  });

  describe('the switch of the AI correction', () => {
    const aiSwitch = (): HTMLInputElement => field<HTMLInputElement>('speech-ai-correction');

    it('shows the switch with its label and the hint on what goes to the model', async () => {
      await create();

      expect(aiSwitch().getAttribute('role')).toBe('switch');
      expect(aiSwitch().checked).toBe(true);
      expect(textOf(host.querySelector('label[for="speech-ai-correction"]'))).toBe('AI correction after the recording');
      expect(aiSwitch().getAttribute('aria-describedby')).toBe('speech-ai-correction-hint speech-error');
      expect(textOf(field('speech-ai-correction-hint'))).toContain('never the recording');
    });

    it('shows the stored value off', async () => {
      await create({ ...LOCAL, aiCorrection: false });

      expect(aiSwitch().checked).toBe(false);
    });

    it('saves the switch at once with the stored engine, busy while it runs, then shows a toast', async () => {
      await create();

      aiSwitch().click();
      await settle(fixture);

      const request = put();
      expect(request.request.body).toEqual({ engine: 'LocalStt', aiCorrection: false });
      expect(aiSwitch().disabled).toBe(true);
      expect(engine().disabled).toBe(true);

      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, aiCorrection: false });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(aiSwitch().disabled).toBe(false);
      expect(aiSwitch().checked).toBe(false);
      expect(TestBed.inject(ToastService).toasts().length).toBe(1);
    });

    it('puts the switch back after a refusal and names it', async () => {
      await create();

      aiSwitch().click();
      await settle(fixture);
      await answerSave(put(), { status: 500, statusText: 'x' });

      expect(aiSwitch().checked).toBe(true);
      expect(errorText()).toBe('That did not work. Please try again.');
      http.expectNone(SETTINGS_URL);
    });
  });

  describe('the switch of the local smoothing', () => {
    const cleanupSwitch = (): HTMLInputElement => field<HTMLInputElement>('speech-cleanup');
    const cleanupState = (): string => textOf(field('speech-cleanup-state'));

    it('shows the switch off by default with its label and the hint on what it protects', async () => {
      await create();

      expect(cleanupSwitch().getAttribute('role')).toBe('switch');
      expect(cleanupSwitch().checked).toBe(false);
      expect(cleanupSwitch().disabled).toBe(false);
      expect(textOf(host.querySelector('label[for="speech-cleanup"]'))).toBe('Smooth dictation (local)');
      expect(cleanupSwitch().getAttribute('aria-describedby')).toBe('speech-cleanup-hint speech-cleanup-state speech-error');
      expect(textOf(field('speech-cleanup-hint'))).toContain('Numbers, negations and names are protected');
      expect(cleanupState()).toBe('');
    });

    it('is disabled with a note while no local service is set up, and saves nothing', async () => {
      await create({ ...LOCAL, cleanupService: 'NotConfigured' });

      expect(cleanupSwitch().disabled).toBe(true);
      expect(cleanupState()).toBe(
        'No local smoothing service is set up. Its address is entered in the server configuration (Distill:Speech:CleanupUrl).',
      );
      cleanupSwitch().click();
      await settle(fixture);
      http.expectNone((request) => request.method === 'PUT');
    });

    it('can still be switched off when it is on and the service is no longer set up', async () => {
      await create({ ...LOCAL, cleanup: true, cleanupService: 'NotConfigured' });

      expect(cleanupSwitch().disabled).toBe(false);
      cleanupSwitch().click();
      await settle(fixture);

      const request = put();
      expect(request.request.body).toEqual({ engine: 'LocalStt', cleanup: false });
      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, cleanupService: 'NotConfigured' });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
      expect(cleanupSwitch().disabled).toBe(true);
    });

    it('says when the service does not answer and stays switchable', async () => {
      await create({ ...LOCAL, cleanup: true, cleanupService: 'Unreachable' });

      expect(cleanupSwitch().checked).toBe(true);
      expect(cleanupSwitch().disabled).toBe(false);
      expect(cleanupState()).toContain('is not answering right now');
    });

    it('shows the hint about slowness and keeps the switch as stored', async () => {
      await create({ ...LOCAL, cleanup: true, cleanupOftenSlow: true });

      expect(cleanupSwitch().checked).toBe(true);
      expect(cleanupState()).toBe('Smoothing was often too slow recently, the raw text was kept.');
    });

    it('saves the switch at once with the stored engine, busy while it runs, then shows a toast', async () => {
      await create();

      cleanupSwitch().click();
      await settle(fixture);

      const request = put();
      expect(request.request.body).toEqual({ engine: 'LocalStt', cleanup: true });
      expect(cleanupSwitch().disabled).toBe(true);
      expect(field<HTMLInputElement>('speech-ai-correction').disabled).toBe(true);

      await answerSave(request, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, cleanup: true });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(cleanupSwitch().disabled).toBe(false);
      expect(cleanupSwitch().checked).toBe(true);
      expect(TestBed.inject(ToastService).toasts().length).toBe(1);
    });

    it('puts the switch back after a refusal and names it', async () => {
      await create();

      cleanupSwitch().click();
      await settle(fixture);
      await answerSave(put(), { status: 500, statusText: 'x' });

      expect(cleanupSwitch().checked).toBe(false);
      expect(errorText()).toBe('That did not work. Please try again.');
    });
  });

  describe('speech pause', () => {
    beforeEach(() => globalThis.localStorage.clear());
    afterEach(() => globalThis.localStorage.clear());

    it('shows the slider at 1000 ms by default, from 500 to 3000 in steps of 100, with the hint', async () => {
      await create();

      const slider = field<HTMLInputElement>('speech-pause');
      expect(slider.type).toBe('range');
      expect([slider.min, slider.max, slider.step, slider.value]).toEqual(['500', '3000', '100', '1000']);
      expect(textOf(field('speech-pause-value'))).toBe('1000 ms');
      expect(textOf(field('speech-pause-hint'))).toContain('this browser only');
    });

    it('stores the pause in this browser when the slider is let go, without a request', async () => {
      await create();
      const slider = field<HTMLInputElement>('speech-pause');

      slider.value = '1800';
      slider.dispatchEvent(new Event('input'));
      await settle(fixture);
      expect(textOf(field('speech-pause-value'))).toBe('1800 ms');
      expect(globalThis.localStorage.getItem('distill.speech-pause-ms')).toBeNull();

      slider.dispatchEvent(new Event('change'));
      await settle(fixture);

      expect(globalThis.localStorage.getItem('distill.speech-pause-ms')).toBe('1800');
      http.expectNone((request) => request.method === 'PUT');
    });

    it('starts from the pause stored in this browser', async () => {
      globalThis.localStorage.setItem('distill.speech-pause-ms', '2500');

      await create();

      expect(field<HTMLInputElement>('speech-pause').value).toBe('2500');
    });
  });
});
