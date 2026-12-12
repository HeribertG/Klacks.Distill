// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SpeechSettings } from '../../../domain/models/speech/speech-settings.interface';
import { VoiceStatus } from '../../../domain/models/speech/voice-status.interface';
import { FakeAudioContext, installAudio, removeAudio } from '../../../testing/fake-audio.testing';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { MicrophoneAccessService } from '../../../infrastructure/media/microphone-access.service';
import { ToastService } from '../../toast/toast.service';
import { SpeechVoiceCardComponent } from './speech-voice-card.component';

const SETTINGS_URL = '/api/speech/settings';
const VOICE_URL = '/api/speech/voice';
const SYNTHESIZE_URL = '/api/speech/synthesize';
const STORED: SpeechSettings = {
  engine: 'LocalStt',
  spokenReplies: true,
  replyVoice: 'supertonic:F1',
  aiCorrection: true,
  cleanup: false,
  cleanupService: 'NotConfigured',
  cleanupOftenSlow: false,
};
const READY: VoiceStatus = { ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' };
const NO_CONTENT = { status: 204, statusText: 'No Content' };

describe('SpeechVoiceCardComponent', () => {
  let fixture: ComponentFixture<SpeechVoiceCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const create = async (settings: SpeechSettings = STORED, voice: VoiceStatus = READY): Promise<void> => {
    installAudio();
    TestBed.configureTestingModule({
      imports: [SpeechVoiceCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SpeechVoiceCardComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
    http.expectOne(SETTINGS_URL).flush(settings);
    http.expectOne(VOICE_URL).flush(voice);
    await settle(fixture);
  };

  const field = <T extends HTMLElement>(id: string): T => host.querySelector(`#${id}`) as T;
  const toasts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => String(toast.textOrTpl));
  const reload = async (settings: SpeechSettings = STORED, voice: VoiceStatus = READY): Promise<void> => {
    http.expectOne(SETTINGS_URL).flush(settings);
    http.expectOne(VOICE_URL).flush(voice);
    await settle(fixture);
  };

  afterEach(() => {
    http.verify();
    removeAudio();
    TestBed.resetTestingModule();
  });

  it('has the title, the sentence on where the text goes, the switch on by default and the label of the computer-generated voice', async () => {
    await create();

    expect(textOf(host.querySelector('h3#voice-title'))).toBe('Speech output');
    expect(textOf(field('voice-privacy'))).toContain('never to the AI provider and never to a cloud service');
    expect(field<HTMLInputElement>('voice-replies').checked).toBe(true);
    expect(field<HTMLInputElement>('voice-replies').getAttribute('role')).toBe('switch');
    expect(textOf(field('voice-replies-hint'))).toContain('On by default');
    expect(textOf(field('voice-generated'))).toBe('Computer-generated voice');
  });

  it('offers the ten voices and has the stored one chosen', async () => {
    await create({ ...STORED, replyVoice: 'supertonic:M3' });

    const select = field<HTMLSelectElement>('voice-select');
    expect(Array.from(select.options).map((option) => option.value)).toEqual([
      'supertonic:F1', 'supertonic:F2', 'supertonic:F3', 'supertonic:F4', 'supertonic:F5',
      'supertonic:M1', 'supertonic:M2', 'supertonic:M3', 'supertonic:M4', 'supertonic:M5',
    ]);
    expect(textOf(select.options[0])).toBe('Voice F1 (female)');
    expect(textOf(select.options[9])).toBe('Voice M5 (male)');
    expect(select.value).toBe('supertonic:M3');
  });

  it('commands are icons with a tooltip and an accessible name: check again, sample', async () => {
    await create();

    for (const [id, name] of [
      ['voice-status-refresh', 'Check the voice again'],
      ['voice-sample', 'Listen to a sample'],
    ]) {
      const button = field<HTMLButtonElement>(id);
      expect(button.getAttribute('aria-label')).toBe(name);
      expect(button.getAttribute('title')).toBe(name);
      expect(button.querySelector('fa-icon')).not.toBeNull();
      expect(textOf(button)).toBe('');
    }
  });

  describe('the state of the voice', () => {
    it.each([
      [READY, 'The voice is ready.', false],
      [{ ...READY, ready: false, reason: 'VoiceNotInstalled' }, 'The voice is not installed yet. Distill loads the speech models automatically at the start.', true],
      [
        { ...READY, ready: false, reason: 'ModelsInstalling', models: 'Installing' as const },
        'Speech models are being loaded … The first start takes a few minutes, then it works by itself.',
        true,
      ],
      [
        { ...READY, ready: false, reason: 'ModelsInstallRetrying', models: 'FailedWillRetry' as const },
        'The speech models could not be loaded yet (for example without internet). Distill tries again automatically.',
        true,
      ],
      [{ ...READY, ready: false, reason: 'NotConfigured' }, 'Speech output is switched off. Choose the engine «Local (Klacks.Stt)» under speech recognition.', true],
      [{ ...READY, ready: false, reason: 'Unreachable' }, 'Speech output on this computer is not running. Start Distill with its start script, which starts it too.', true],
      [{ ...READY, ready: false, reason: 'Refused' }, 'Klacks.Stt refused.', true],
    ])('shows %j as "%s" and the sample icon is off: %s', async (voice, text, off) => {
      await create(STORED, voice);

      expect(textOf(field('voice-status'))).toBe(text);
      expect(field<HTMLButtonElement>('voice-sample').disabled).toBe(off);
    });

    it('asks both again with the refresh icon', async () => {
      await create();

      field<HTMLButtonElement>('voice-status-refresh').click();
      await settle(fixture);

      await reload(STORED, { ...READY, ready: false, reason: 'Unreachable' });
      expect(textOf(field('voice-status'))).toBe('Speech output on this computer is not running. Start Distill with its start script, which starts it too.');
    });
  });

  describe('the switch', () => {
    it('is saved at once with the engine repeated, then both are read again and a toast says so', async () => {
      await create();

      const input = field<HTMLInputElement>('voice-replies');
      input.checked = false;
      input.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);

      const put = http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'PUT');
      expect(put.request.body).toEqual({ engine: 'LocalStt', spokenReplies: false });
      put.flush(null, NO_CONTENT);
      await settle(fixture);
      await reload({ ...STORED, spokenReplies: false });

      expect(toasts()).toEqual(['Saved.']);
      expect(field<HTMLInputElement>('voice-replies').checked).toBe(false);
    });

    it('goes back and shows the text when the save is refused', async () => {
      await create();

      const input = field<HTMLInputElement>('voice-replies');
      input.checked = false;
      input.dispatchEvent(new Event('change', { bubbles: true }));
      await settle(fixture);
      http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'PUT').flush(null, { status: 500, statusText: 'x' });
      await settle(fixture);

      expect(input.checked).toBe(true);
      expect(textOf(field('voice-error'))).toBe('That did not work. Please try again.');
      expect(toasts()).toEqual([]);
    });
  });

  describe('the voice', () => {
    it('is saved at once when another one is chosen', async () => {
      await create();

      typeInto(field<HTMLSelectElement>('voice-select'), 'supertonic:F4');
      await settle(fixture);

      const put = http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'PUT');
      expect(put.request.body).toEqual({ engine: 'LocalStt', replyVoice: 'supertonic:F4' });
      put.flush(null, NO_CONTENT);
      await settle(fixture);
      await reload({ ...STORED, replyVoice: 'supertonic:F4' });

      expect(field<HTMLSelectElement>('voice-select').value).toBe('supertonic:F4');
    });

    it('goes back and shows the text when the voice is refused', async () => {
      await create();

      typeInto(field<HTMLSelectElement>('voice-select'), 'supertonic:M2');
      await settle(fixture);
      http.expectOne((request) => request.url === SETTINGS_URL && request.method === 'PUT').flush({ errors: { ReplyVoice: ['x'] } }, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(field<HTMLSelectElement>('voice-select').value).toBe('supertonic:F1');
      expect(textOf(field('voice-error'))).toBe('Distill does not accept this voice. Choose it again.');
    });
  });

  describe('the sample', () => {
    it('speaks one fixed sentence in the page language when the voice is ready, also with the switch off', async () => {
      await create({ ...STORED, spokenReplies: false });

      field<HTMLButtonElement>('voice-sample').click();
      await settle(fixture);

      expect(FakeAudioContext.instances).toHaveLength(1);
      const request = http.expectOne(SYNTHESIZE_URL);
      expect(request.request.body).toEqual({ text: 'Hello, this is what the computer voice of Distill sounds like.', language: 'en' });
      request.flush(new Uint8Array([1, 2, 3, 4]).buffer);
      await settle(fixture);

      expect(field('voice-sample-stop')).not.toBeNull();
      field<HTMLButtonElement>('voice-sample-stop').click();
      await settle(fixture);
      expect(field('voice-sample')).not.toBeNull();
      expect(FakeAudioContext.instances[0].closed).toBe(true);
    });

    it('shows the translated text and no server text when the voice is not installed', async () => {
      await create();

      field<HTMLButtonElement>('voice-sample').click();
      await settle(fixture);
      http.expectOne(SYNTHESIZE_URL).flush(Uint8Array.from([...'{"kind":"VoiceNotInstalled"}'].map((character) => character.charCodeAt(0))).buffer, { status: 409, statusText: 'Conflict' });
      await settle(fixture);

      expect(textOf(field('voice-sample-error'))).toBe('The voice is not installed yet. Distill loads the speech models automatically at the start.');
    });

    it('ends the speech when the card ends', async () => {
      await create();
      field<HTMLButtonElement>('voice-sample').click();
      await settle(fixture);
      http.expectOne(SYNTHESIZE_URL).flush(new Uint8Array([1]).buffer);
      await settle(fixture);

      fixture.destroy();

      expect(FakeAudioContext.instances[0].closed).toBe(true);
    });
  });

  describe('speech interruption', () => {
    beforeEach(() => globalThis.localStorage.clear());
    afterEach(() => globalThis.localStorage.clear());

    it('has the switch off by default, with the hint about the headset', async () => {
      await create();

      const toggle = field<HTMLInputElement>('voice-barge-in');
      expect(toggle.checked).toBe(false);
      expect(toggle.getAttribute('role')).toBe('switch');
      expect(textOf(field('voice-barge-in-hint'))).toContain('Off by default');
      expect(textOf(field('voice-barge-in-hint'))).toContain('headset');
    });

    it('stores the switch in this browser at once, after asking for the microphone, without a request or a toast', async () => {
      const probe = vi.spyOn(MicrophoneAccessService.prototype, 'probe').mockResolvedValue('ok');
      await create();
      const toggle = field<HTMLInputElement>('voice-barge-in');

      toggle.click();
      await settle(fixture);
      expect(globalThis.localStorage.getItem('distill.barge-in')).toBe('on');

      toggle.click();
      await settle(fixture);
      expect(globalThis.localStorage.getItem('distill.barge-in')).toBe('off');
      expect(toasts()).toEqual([]);
      expect(probe).toHaveBeenCalledTimes(1);
      expect(field('voice-barge-in-denied')).toBeNull();
      probe.mockRestore();
    });

    it('keeps the switch off and says why when the microphone is refused', async () => {
      const probe = vi.spyOn(MicrophoneAccessService.prototype, 'probe').mockResolvedValue('denied');
      await create();
      const toggle = field<HTMLInputElement>('voice-barge-in');

      toggle.click();
      await settle(fixture);

      expect(toggle.checked).toBe(false);
      expect(globalThis.localStorage.getItem('distill.barge-in')).toBe('off');
      expect(textOf(field('voice-barge-in-denied'))).toBe('This needs access to the microphone. Allow the microphone in the browser, then switch it on again.');
      probe.mockRestore();
    });
  });
});
