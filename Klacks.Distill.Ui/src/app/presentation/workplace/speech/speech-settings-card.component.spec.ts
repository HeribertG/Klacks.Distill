// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SpeechSettings } from '../../../domain/models/speech/speech-settings.interface';
import { SpeechStatus } from '../../../domain/models/speech/speech-status.interface';
import { SECRET_KEY, settle, textOf, typeInto } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ToastService } from '../../toast/toast.service';
import { SpeechSettingsCardComponent } from './speech-settings-card.component';

const SETTINGS_URL = '/api/speech/settings';
const STATUS_URL = '/api/speech/status';
const LOCAL: SpeechSettings = {
  engine: 'LocalStt',
  localSttUrl: 'http://127.0.0.1:8099/',
  hasApiKey: false,
  spokenReplies: true,
  replyVoice: 'supertonic:F1',
};
const REMOTE: SpeechSettings = { ...LOCAL, localSttUrl: 'https://stt.example.org/' };
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const READY: SpeechStatus = { engine: 'LocalStt', ready: true, reason: null };

describe('SpeechSettingsCardComponent', () => {
  let fixture: ComponentFixture<SpeechSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let sentPut: TestRequest | null = null;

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
  const save = (): HTMLButtonElement => field<HTMLButtonElement>('speech-save');
  const errorText = (): string => textOf(field('speech-error'));

  const submit = async (): Promise<void> => {
    sentPut = null;
    save().click();
    await settle(fixture);
  };

  const put = (): TestRequest => (sentPut ??= http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'PUT'));

  const answerSave = async (init: { status: number; statusText: string }, body: object | null = null): Promise<void> => {
    put().flush(body, init);
    sentPut = null;
    await settle(fixture);
  };

  const chooseEngine = async (engine: string): Promise<void> => {
    typeInto(field<HTMLSelectElement>('speech-engine'), engine);
    await settle(fixture);
  };

  const typeAddress = async (value: string): Promise<void> => {
    typeInto(field<HTMLInputElement>('speech-address'), value);
    await settle(fixture);
  };

  const typeKey = async (value: string): Promise<void> => {
    typeInto(field<HTMLInputElement>('speech-key'), value);
    await settle(fixture);
  };

  afterEach(() => {
    sentPut = null;
    http.verify();
    TestBed.resetTestingModule();
  });

  describe('the card', () => {
    it('has the title, one sentence on privacy and no cloud or browser engine', async () => {
      await create();

      expect(textOf(host.querySelector('h3#speech-title'))).toBe('Speech recognition');
      expect(textOf(field('speech-privacy'))).toBe(
        'Distill sends a recording only to the address entered here. You run Klacks.Stt yourself, usually on your computer: it is not part of Distill and must be installed and started separately. No cloud service is offered.',
      );
      const options = Array.from(field<HTMLSelectElement>('speech-engine').options);
      expect(options.map((option) => [option.value, textOf(option)])).toEqual([
        ['None', 'None'],
        ['LocalStt', 'Local (Klacks.Stt)'],
      ]);
      expect(field<HTMLSelectElement>('speech-engine').value).toBe('LocalStt');
    });

    it('commands are icons with a tooltip and an accessible name: save, ask again', async () => {
      await create();

      for (const [id, name] of [
        ['speech-save', 'Save'],
        ['speech-status-refresh', 'Check again'],
      ]) {
        const button = field<HTMLButtonElement>(id);
        expect(button.getAttribute('aria-label')).toBe(name);
        expect(button.getAttribute('title')).toBe(name);
        expect(button.querySelector('fa-icon')).not.toBeNull();
        expect(textOf(button)).toBe('');
      }
    });

    it('shows the address, the placeholder and the rule of the address for the local engine', async () => {
      await create();

      const address = field<HTMLInputElement>('speech-address');
      expect(address.value).toBe('http://127.0.0.1:8099/');
      expect(address.placeholder).toBe('http://127.0.0.1:5095/');
      expect(address.getAttribute('autocomplete')).toBe('off');
      expect(textOf(field('speech-address-hint'))).toContain('https://');
      expect(textOf(field('speech-address-hint'))).toContain('localhost, 127.0.0.1 or [::1]');
    });

    it('shows no address and no key for the engine "None"', async () => {
      await create({ engine: 'None', localSttUrl: null, hasApiKey: false, spokenReplies: true, replyVoice: 'supertonic:F1' });

      expect(field('speech-address')).toBeNull();
      expect(field('speech-key')).toBeNull();
      expect(field<HTMLSelectElement>('speech-engine').value).toBe('None');
      expect(save().disabled).toBe(true);
    });

    it('shows the address and the key field when the engine is switched to the local one', async () => {
      await create({ engine: 'None', localSttUrl: null, hasApiKey: false, spokenReplies: true, replyVoice: 'supertonic:F1' });

      await chooseEngine('LocalStt');

      expect(field<HTMLInputElement>('speech-address').value).toBe('');
      expect(field('speech-key')).toBeNull();
      expect(save().disabled).toBe(false);
      await typeAddress('https://stt.example.org/');
      expect(field('speech-key')).not.toBeNull();
    });

    it('shows no key field and no note on the key for Klacks.Stt on this computer without a stored key', async () => {
      await create();

      expect(field('speech-key')).toBeNull();
      expect(field('speech-status-hint')).toBeNull();
    });

    it('keeps the key field while a key is typed, even when the address turns back to this computer', async () => {
      await create(REMOTE);
      await typeKey('k');

      await typeAddress('http://127.0.0.1:8099/');

      expect(field('speech-key')).not.toBeNull();
    });

    it('offers a password field that opts out of password managers, empty, with the hint when Klacks.Stt asks for a key', async () => {
      await create(REMOTE);

      const key = field<HTMLInputElement>('speech-key');
      expect(key.type).toBe('password');
      expect(key.value).toBe('');
      expect(key.getAttribute('autocomplete')).toBe('new-password');
      expect(textOf(field('speech-key-hint'))).toContain('Only needed when Klacks.Stt runs on another computer');
      expect(textOf(field('speech-key-state'))).toBe('');
    });

    it('says "A key is stored." and offers to delete it only when a key is stored', async () => {
      await create({ ...LOCAL, hasApiKey: true });

      expect(textOf(field('speech-key-state'))).toBe('A key is stored.');
      expect(textOf(host.querySelector('label[for="speech-clear-key"]'))).toBe('Delete the key');
      expect(JSON.stringify(host.innerHTML)).not.toContain('value="sk-');
    });

    it('does not offer to delete a key that is not stored', async () => {
      await create();

      expect(field('speech-clear-key')).toBeNull();
    });

    it('hides the key field while "delete the key" is checked and sends the deletion', async () => {
      await create({ ...LOCAL, hasApiKey: true });

      const clear = field<HTMLInputElement>('speech-clear-key');
      clear.checked = true;
      clear.dispatchEvent(new Event('change'));
      await settle(fixture);

      expect(field('speech-key')).toBeNull();
      expect(save().disabled).toBe(false);
      await submit();
      expect(put().request.body).toEqual({ engine: 'LocalStt', clearApiKey: true });
      await answerSave(NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, hasApiKey: false });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
      expect(field<HTMLInputElement>('speech-clear-key')).toBeNull();
    });
  });

  describe('the state of Klacks.Stt', () => {
    it.each([
      [{ engine: 'LocalStt', ready: true, reason: null }, 'Klacks.Stt answers.'],
      [{ engine: 'None', ready: false, reason: 'NotConfigured' }, 'Speech recognition is not set up.'],
      [{ engine: 'LocalStt', ready: false, reason: 'Unreachable' }, 'Klacks.Stt does not answer.'],
      [{ engine: 'LocalStt', ready: false, reason: 'Refused' }, 'Klacks.Stt refused the request.'],
    ])('shows an icon and the text for the status %j', async (status, text) => {
      await create(LOCAL, status as SpeechStatus);

      expect(textOf(field('speech-status'))).toBe(text);
      expect(field('speech-status').querySelector('fa-icon')).not.toBeNull();
    });

    it('says that the check does not test the key', async () => {
      await create(REMOTE);

      expect(textOf(field('speech-status-hint'))).toContain('does not test the key');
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
      expect(textOf(field('speech-status'))).toBe('Klacks.Stt does not answer.');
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
    it('shows the error with an icon command to load again, and no form', async () => {
      await create(null);

      expect(textOf(field('speech-load-error'))).toBe('That did not work. Please try again.');
      expect(field('speech-engine')).toBeNull();
      expect(field('speech-save')).toBeNull();
      expect(field<HTMLButtonElement>('speech-reload').getAttribute('aria-label')).toBe('Load again');

      field<HTMLButtonElement>('speech-reload').click();
      http.expectOne(SETTINGS_URL).flush(LOCAL);
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(field('speech-load-error')).toBeNull();
      expect(field('speech-engine')).not.toBeNull();
    });
  });

  describe('save', () => {
    it('is switched off while nothing differs, also with the address typed without the trailing slash', async () => {
      await create();
      expect(save().disabled).toBe(true);

      await typeAddress('http://127.0.0.1:8099');

      expect(save().disabled).toBe(true);
    });

    it('is switched on by another engine, another address or a typed key', async () => {
      await create(REMOTE);

      await typeAddress('https://stt.example.org:8443/');
      expect(save().disabled).toBe(false);
      await typeAddress('https://stt.example.org/');
      expect(save().disabled).toBe(true);
      await typeKey('k');
      expect(save().disabled).toBe(false);
    });

    it('sends only the engine when only the engine changes, shows a toast and loads the settings and the state again', async () => {
      await create();
      await chooseEngine('None');

      await submit();
      const request = put();
      expect(request.request.body).toEqual({ engine: 'None' });
      request.flush(null, NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, engine: 'None' });
      http.expectOne(STATUS_URL).flush({ engine: 'None', ready: false, reason: 'NotConfigured' });
      await settle(fixture);

      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Saved.']);
      expect(errorText()).toBe('');
      expect(save().disabled).toBe(true);
    });

    it('sends the address only when it changed, trimmed, and never an empty one', async () => {
      await create();
      await typeAddress('  http://localhost:8099 ');

      await submit();

      expect(put().request.body).toEqual({ engine: 'LocalStt', localSttUrl: 'http://localhost:8099' });
      await answerSave(NO_CONTENT);
      http.expectOne(SETTINGS_URL);
      http.expectOne(STATUS_URL);
    });

    it('sends the typed key, empties the field at once and keeps nothing of the key in the page', async () => {
      await create(REMOTE);
      await typeKey(SECRET_KEY);

      await submit();

      expect(field<HTMLInputElement>('speech-key').value).toBe('');
      expect(put().request.body).toEqual({ engine: 'LocalStt', apiKey: SECRET_KEY });
      await answerSave(NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...REMOTE, hasApiKey: true });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);
      expect(host.innerHTML).not.toContain(SECRET_KEY);
      expect(field<HTMLInputElement>('speech-key').value).toBe('');
    });

    it('empties the key field and says so when the save failed, so the key is not left lying around', async () => {
      await create(REMOTE);
      await typeKey(SECRET_KEY);

      await submit();
      await answerSave({ status: 500, statusText: 'x' });

      expect(field<HTMLInputElement>('speech-key').value).toBe('');
      expect(errorText()).toContain('That did not work');
      expect(errorText()).toContain('the key field is empty now');
      expect(host.innerHTML).not.toContain(SECRET_KEY);
    });

    it('wipes the typed key when the card ends', async () => {
      await create(REMOTE);
      await typeKey(SECRET_KEY);
      const component = fixture.componentInstance as unknown as { apiKey: () => string };
      expect(component.apiKey()).toBe(SECRET_KEY);

      fixture.destroy();

      expect(component.apiKey()).toBe('');
    });

    it('sends one request for a double click', async () => {
      await create();
      await chooseEngine('None');

      const form = host.querySelector('form') as HTMLFormElement;
      form.dispatchEvent(new Event('submit', { cancelable: true }));
      form.dispatchEvent(new Event('submit', { cancelable: true }));
      await settle(fixture);

      expect(put().request.body).toEqual({ engine: 'None' });
      expect(save().disabled).toBe(true);
      await answerSave(NO_CONTENT);
      http.expectOne(SETTINGS_URL);
      http.expectOne(STATUS_URL);
    });
  });

  describe('the entries are checked before anything is sent', () => {
    it('asks for the address for the local engine', async () => {
      await create({ engine: 'None', localSttUrl: null, hasApiKey: false, spokenReplies: true, replyVoice: 'supertonic:F1' });
      await chooseEngine('LocalStt');

      await submit();

      http.expectNone((request) => request.method === 'PUT');
      expect(errorText()).toBe('Enter the address of Klacks.Stt.');
    });

    it.each(['http://192.168.1.20:5200/', 'ftp://127.0.0.1/', 'http://user:pw@127.0.0.1/', 'http://127.0.0.1/?x=1', 'not an address'])(
      'refuses the address %s like the API does',
      async (address) => {
        await create();
        await typeAddress(address);

        await submit();

        http.expectNone((request) => request.method === 'PUT');
        expect(errorText()).toContain('Distill does not accept this address');
      },
    );

    it.each(['https://stt.example.org:8443/', 'http://localhost:8099/', 'http://[::1]:8099/'])('lets the address %s go to the API', async (address) => {
      await create();
      await typeAddress(address);

      await submit();

      expect(put().request.body).toEqual({ engine: 'LocalStt', localSttUrl: address });
      await answerSave(NO_CONTENT);
      http.expectOne(SETTINGS_URL);
      http.expectOne(STATUS_URL);
    });

    it('clears the text of a refused entry when the field is changed', async () => {
      await create();
      await typeAddress('nonsense');
      await submit();
      expect(errorText()).not.toBe('');

      await typeAddress('http://127.0.0.1:1/');

      expect(errorText()).toBe('');
    });
  });

  describe('the key is dropped by a new address', () => {
    it('warns when the protocol, server or port changes and a key is stored, and not for the same server', async () => {
      await create({ ...LOCAL, hasApiKey: true });
      expect(field('speech-key-warning')).toBeNull();

      await typeAddress('http://127.0.0.1:8099/other/path');
      expect(field('speech-key-warning')).toBeNull();

      await typeAddress('http://localhost:8099/');
      expect(textOf(field('speech-key-warning'))).toContain('Distill then deletes the stored key');
      expect(field('speech-key-warning').getAttribute('role')).toBe('status');
    });

    it('does not warn without a stored key', async () => {
      await create();

      await typeAddress('http://localhost:8099/');

      expect(field('speech-key-warning')).toBeNull();
    });

    it('does not warn once a key is typed for the new address', async () => {
      await create({ ...LOCAL, hasApiKey: true });
      await typeAddress('http://localhost:8099/');
      expect(field('speech-key-warning')).not.toBeNull();

      await typeKey('new-key');

      expect(field('speech-key-warning')).toBeNull();
    });
  });

  describe('a refused save', () => {
    const problem = (name: string): object => ({ errors: { [name]: ['The input was not valid.'] } });
    const refuse = async (status: number, body: object | null = null): Promise<void> => {
      await create();
      await chooseEngine('None');
      await submit();
      await answerSave({ status, statusText: 'x' }, body);
    };

    it.each([
      ['Engine', 'Distill does not accept this engine. Choose it again.'],
      ['$.engine', 'Distill does not accept this engine. Choose it again.'],
      ['LocalSttUrl', 'Distill does not accept this address. Use https://, or http:// only for a service on this computer.'],
      ['ApiKey', 'The key is too long.'],
    ])('names the text of the 400 field %s', async (name, text) => {
      await refuse(400, problem(name));

      expect(errorText()).toBe(text);
    });

    it('uses the general text for another 400', async () => {
      await refuse(400, problem('Other'));

      expect(errorText()).toBe('Distill does not accept these entries. Check the address and the key.');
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
      await submit();

      put().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(errorText()).toContain('Distill does not answer');
    });

    it('says nothing for a 401 and shows no toast', async () => {
      await refuse(401);

      expect(errorText()).toBe('');
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });

    it('keeps the entries after a refusal, can be saved again, and then clears the text', async () => {
      await refuse(500);
      expect(field<HTMLSelectElement>('speech-engine').value).toBe('None');
      expect(save().disabled).toBe(false);

      await submit();
      await answerSave(NO_CONTENT);
      http.expectOne(SETTINGS_URL).flush({ ...LOCAL, engine: 'None' });
      http.expectOne(STATUS_URL).flush(READY);
      await settle(fixture);

      expect(errorText()).toBe('');
    });

    it('does not load anything again after a refusal', async () => {
      await refuse(400, problem('Engine'));

      http.expectNone(SETTINGS_URL);
      http.expectNone(STATUS_URL);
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

    it('stores the pause in this browser when the slider is let go, without the save icon or a request', async () => {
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
      expect(save().disabled).toBe(true);
      http.expectNone((request) => request.method === 'PUT');
    });

    it('starts from the pause stored in this browser', async () => {
      globalThis.localStorage.setItem('distill.speech-pause-ms', '2500');

      await create();

      expect(field<HTMLInputElement>('speech-pause').value).toBe('2500');
    });
  });
});
