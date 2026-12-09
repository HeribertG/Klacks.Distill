// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { Subject } from 'rxjs';
import { AssistantSpeech } from '../../domain/constants/assistant-speech.constants';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { VoiceStatus } from '../../domain/models/speech/voice-status.interface';
import { DataSpeechService } from '../../infrastructure/api/data-speech.service';
import { FakeAudioContext, installAudio, removeAudio } from '../../testing/fake-audio.testing';
import { LanguageService } from '../preferences/language.service';
import { AssistantSpeechService } from './assistant-speech.service';
import { AssistantTurnService } from './assistant-turn.service';

const READY: VoiceStatus = { ready: true, reason: null, spokenReplies: true, replyVoice: 'supertonic:F1', models: 'Ready' };
const SENTENCE_ONE = 'Das ist der erste ganze Satz. ';
const SENTENCE_TWO = 'Das ist der zweite ganze Satz. ';
const AUDIO = (): ArrayBuffer => new Uint8Array([1, 2, 3, 4]).buffer;

interface Call {
  readonly text: string;
  readonly language: UiLanguage;
  readonly answer: Subject<ArrayBuffer | null>;
}

describe('AssistantSpeechService', () => {
  let speech: AssistantSpeechService;
  let turns: AssistantTurnService;
  let language: WritableSignal<UiLanguage>;
  let calls: Call[];
  let statusAnswer: Subject<VoiceStatus>;
  let synthesize: ReturnType<typeof vi.fn>;

  const settle = async (): Promise<void> => {
    await vi.advanceTimersByTimeAsync(0);
    TestBed.tick();
    await vi.advanceTimersByTimeAsync(0);
  };
  const enable = (status: VoiceStatus = READY): void => {
    speech.refresh();
    statusAnswer.next(status);
  };
  const say = async (...texts: string[]): Promise<void> => {
    turns.answerEvents.next({ kind: 'begin' });
    for (const text of texts) turns.answerEvents.next({ kind: 'text', text });
    await settle();
  };
  const play = async (call: Call): Promise<void> => {
    call.answer.next(AUDIO());
    await settle();
  };
  const context = (): FakeAudioContext => FakeAudioContext.instances[0];

  beforeEach(() => {
    vi.useFakeTimers();
    installAudio();
    calls = [];
    language = signal<UiLanguage>('de');
    statusAnswer = new Subject<VoiceStatus>();
    synthesize = vi.fn((text: string, lang: UiLanguage) => {
      const answer = new Subject<ArrayBuffer | null>();
      calls.push({ text, language: lang, answer });
      return answer.asObservable();
    });
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: DataSpeechService, useValue: { voiceStatus: () => statusAnswer.asObservable(), synthesize } },
        { provide: LanguageService, useValue: { language } },
      ],
    });
    speech = TestBed.inject(AssistantSpeechService);
    turns = TestBed.inject(AssistantTurnService);
  });

  afterEach(() => {
    speech.stop();
    removeAudio();
    vi.useRealTimers();
    TestBed.resetTestingModule();
  });

  describe('when it is switched off or the voice is not ready', () => {
    it('opens no audio and asks for no speech', async () => {
      enable({ ...READY, spokenReplies: false });
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.enabled()).toBe(false);
      expect(FakeAudioContext.instances).toEqual([]);
      expect(synthesize).not.toHaveBeenCalled();
    });

    it.each([[{ ...READY, ready: false, reason: 'VoiceNotInstalled' }], [null]])('stays silent for the status %j', async (status) => {
      speech.refresh();
      if (status === null) statusAnswer.error(new Error('no answer'));
      else statusAnswer.next(status);
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.enabled()).toBe(false);
      expect(synthesize).not.toHaveBeenCalled();
    });

    it.each([
      ['ModelsInstalling', 'speech.models.installing'],
      ['ModelsInstallRetrying', 'speech.models.retrying'],
    ])('gives the calm hint for %s, asks the voice again and speaks once the models are there', async (reason, key) => {
      enable({ ...READY, ready: false, reason });
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.failureKey()).toBe(key);
      expect(speech.refreshing()).toBe(true);
      expect(synthesize).not.toHaveBeenCalled();

      statusAnswer.next(READY);
      speech.prepare();
      await say(SENTENCE_ONE + 'Rest');

      expect(speech.failureKey()).toBeNull();
      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim()]);
    });

    it('gives no hint while the models are installed when spoken replies are off', () => {
      enable({ ...READY, ready: false, reason: 'ModelsInstalling', spokenReplies: false });
      speech.prepare();

      expect(speech.failureKey()).toBeNull();
      expect(speech.refreshing()).toBe(false);
    });

    it('speaks nothing before the first question: events without prepare are ignored', async () => {
      enable();
      await say(SENTENCE_ONE + 'Rest');

      expect(synthesize).not.toHaveBeenCalled();
    });
  });

  describe('when it speaks', () => {
    beforeEach(() => enable());

    it('opens the audio in prepare, before any text', () => {
      speech.prepare();

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
      expect(synthesize).not.toHaveBeenCalled();
    });

    it('sends the sentences in order with the page language and plays them in that order', async () => {
      language.set('fr');
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'Und ein Rest');

      expect(calls.map((call) => [call.text, call.language])).toEqual([[SENTENCE_ONE.trim(), 'fr']]);

      await play(calls[0]);
      expect(context().sources).toHaveLength(1);
      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim(), SENTENCE_TWO.trim()]);

      await play(calls[1]);
      context().sources[0].onended?.();
      await vi.advanceTimersByTimeAsync(AssistantSpeech.SENTENCE_GAP_MS);
      expect(context().sources).toHaveLength(2);
    });

    it('asks for the next sentence only after the decoded one started, never two at once', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      await play(calls[0]);

      expect(calls).toHaveLength(2);
      expect(speech.speaking()).toBe(true);

      await play(calls[1]);
      expect(context().sources).toHaveLength(1);
      expect(speech.speaking()).toBe(true);
      expect(speech.answering()).toBe(true);
    });

    it('skips a piece the route answered with nothing to speak and goes on', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      calls[0].answer.next(null);
      await settle();

      expect(calls.map((call) => call.text)).toEqual([SENTENCE_ONE.trim(), SENTENCE_TWO.trim()]);
      expect(context().sources).toHaveLength(0);
      expect(speech.failureKey()).toBeNull();
    });

    it('speaks the rest at the end and releases the audio when everything was played', async () => {
      speech.prepare();
      await say('Ein kurzes Wort');
      expect(calls).toHaveLength(0);

      turns.answerEvents.next({ kind: 'end' });
      await settle();
      expect(calls.map((call) => call.text)).toEqual(['Ein kurzes Wort']);

      await play(calls[0]);
      expect(context().closed).toBe(false);
      context().sources[0].onended?.();
      await settle();

      expect(context().closed).toBe(true);
      expect(speech.speaking()).toBe(false);
    });

    it('releases the audio at the end when the last sentence had nothing to speak', async () => {
      speech.prepare();
      await say('Nur ein Satz');
      turns.answerEvents.next({ kind: 'end' });
      await settle();
      calls[0].answer.next(null);
      await settle();

      expect(context().closed).toBe(true);
    });

    it('stops at once on cancel: no request goes on, the audio is closed, a late answer plays nothing', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      await play(calls[0]);
      const [source] = context().sources;

      turns.answerEvents.next({ kind: 'cancel' });
      await settle();
      calls[0].answer.next(AUDIO());
      await settle();

      expect(source.stop).toHaveBeenCalled();
      expect(context().closed).toBe(true);
      expect(calls).toHaveLength(2);
      expect(speech.speaking()).toBe(false);
    });

    it('stops the speech of an earlier answer when the next question is prepared', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + 'x');
      await play(calls[0]);

      speech.prepare();

      expect(FakeAudioContext.instances).toHaveLength(2);
      expect(FakeAudioContext.instances[0].closed).toBe(true);
      expect(FakeAudioContext.instances[1].closed).toBe(false);
    });

    it('stops when the page language changes, and speaks again for the next question', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + 'x');
      language.set('en');
      await settle();

      expect(context().closed).toBe(true);

      speech.prepare();
      await say(SENTENCE_TWO + 'x');
      expect(calls.at(-1)).toMatchObject({ text: SENTENCE_TWO.trim(), language: 'en' });
    });

    it('stops on the stop command', async () => {
      speech.prepare();
      await say(SENTENCE_ONE + 'x');

      speech.stop();

      expect(speech.speaking()).toBe(false);
      expect(context().closed).toBe(true);
    });
  });

  describe('speakGreeting', () => {
    const FIRST = 'Guten Morgen, schön dass du da bist.';
    const SECOND = 'Drei neue Notizen warten auf dich.';
    const GREETING = FIRST + ' ' + SECOND;

    it('speaks the greeting sentence by sentence in the page language when the voice is ready and the switch is on, and does not count as an answer for speech interruption', async () => {
      enable();

      speech.speakGreeting(GREETING);
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([[FIRST, 'de']]);
      await play(calls[0]);
      await settle();
      expect(calls.map((call) => call.text)).toEqual([FIRST, SECOND]);
      expect(speech.speaking()).toBe(true);
      expect(speech.greetingSpoken()).toBe(true);
      expect(speech.answering()).toBe(false);
    });

    it('opens the audio in the call itself, so the click handler that calls it starts the sound', () => {
      enable();

      speech.speakGreeting(GREETING);

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
    });

    it('releases the audio when the last sentence was played, and no longer counts as the greeting', async () => {
      enable();
      speech.speakGreeting('Willkommen zurück.');
      await settle();
      await play(calls[0]);
      context().sources[0].onended?.();
      await settle();

      expect(context().closed).toBe(true);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it.each([
      ['the switch for spoken replies is off', { ...READY, spokenReplies: false }],
      ['the voice is not ready', { ...READY, ready: false, reason: 'VoiceNotInstalled' }],
    ])('does nothing when %s', async (_name, status) => {
      enable(status);

      speech.speakGreeting(GREETING);
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(FakeAudioContext.instances).toEqual([]);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it('does nothing for a text of white space only', async () => {
      enable();

      speech.speakGreeting('   ');
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.greetingSpoken()).toBe(false);
    });

    it('ends on the stop command and when a question is prepared', async () => {
      enable();
      speech.speakGreeting(GREETING);
      await settle();

      speech.stop();
      expect(speech.greetingSpoken()).toBe(false);

      speech.speakGreeting(GREETING);
      await settle();
      speech.prepare();
      expect(speech.greetingSpoken()).toBe(false);
      expect(calls[1].answer.observed).toBe(false);
    });
  });

  describe('readExplanation', () => {
    const FIRST = 'Distill schickt Mailtexte an den KI-Anbieter.';
    const SECOND = 'Notizen ohne KI entstehen weiter.';
    const TEXT = FIRST + ' ' + SECOND;

    it('reads the explanation sentence by sentence even with the switch for spoken replies off, and is neither an answer nor the greeting', async () => {
      enable({ ...READY, spokenReplies: false });

      speech.readExplanation('ai-intro', TEXT);
      await settle();
      await play(calls[0]);
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([
        [FIRST, 'de'],
        [SECOND, 'de'],
      ]);
      expect(speech.explanationSpoken()).toBe('ai-intro');
      expect(speech.answering()).toBe(false);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it('opens the audio in the call itself, so the click handler that calls it starts the sound', () => {
      enable();

      speech.readExplanation('ai-intro', TEXT);

      expect(FakeAudioContext.instances).toHaveLength(1);
    });

    it('does nothing when the voice is not ready or the text is white space only', async () => {
      enable({ ...READY, ready: false, reason: 'VoiceNotInstalled' });
      speech.readExplanation('ai-intro', TEXT);
      enable();
      speech.readExplanation('ai-intro', '   ');
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.explanationSpoken()).toBeNull();
    });

    it('hands over to the next explanation and ends on the stop command', async () => {
      enable();
      speech.readExplanation('ai-intro', TEXT);
      await settle();

      speech.readExplanation('budget-hint', SECOND);
      await settle();
      expect(speech.explanationSpoken()).toBe('budget-hint');
      expect(calls[0].answer.observed).toBe(false);

      speech.stop();
      expect(speech.explanationSpoken()).toBeNull();
    });
  });

  describe('readMessage', () => {
    const FIRST = 'Du hast heute drei neue Notizen erhalten.';
    const SECOND = 'Zwei davon betreffen die Offerte.';
    const TEXT = FIRST + ' ' + SECOND;

    it('reads the text sentence by sentence in the page language, names the message being read and is neither an answer nor the greeting', async () => {
      enable();

      speech.readMessage('7', TEXT);
      await settle();
      await play(calls[0]);
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([
        [FIRST, 'de'],
        [SECOND, 'de'],
      ]);
      expect(speech.messageSpoken()).toBe('7');
      expect(speech.answering()).toBe(false);
      expect(speech.greetingSpoken()).toBe(false);
      expect(speech.explanationSpoken()).toBeNull();
    });

    it('opens the audio in the call itself, so the click handler that calls it starts the sound', () => {
      enable();

      speech.readMessage('7', TEXT);

      expect(FakeAudioContext.instances).toHaveLength(1);
      expect(context().resume).toHaveBeenCalled();
    });

    it.each([
      ['the switch for spoken replies is off', { ...READY, spokenReplies: false }],
      ['the voice is not ready', { ...READY, ready: false, reason: 'VoiceNotInstalled' }],
    ])('does nothing when %s', async (_name, status) => {
      enable(status);

      speech.readMessage('7', TEXT);
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(FakeAudioContext.instances).toEqual([]);
      expect(speech.messageSpoken()).toBeNull();
    });

    it('does nothing for a text of white space only', async () => {
      enable();

      speech.readMessage('7', '   ');
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.messageSpoken()).toBeNull();
    });

    it('hands over to another message and stops the first one', async () => {
      enable();
      speech.readMessage('7', TEXT);
      await settle();

      speech.readMessage('8', SECOND);
      await settle();

      expect(speech.messageSpoken()).toBe('8');
      expect(calls[0].answer.observed).toBe(false);
    });

    it('ends on the stop command and when a question is prepared', async () => {
      enable();
      speech.readMessage('7', TEXT);
      await settle();
      speech.stop();
      expect(speech.messageSpoken()).toBeNull();

      speech.readMessage('7', TEXT);
      await settle();
      speech.prepare();
      expect(speech.messageSpoken()).toBeNull();
    });

    it('releases the audio when the last sentence was played, and no longer names the message', async () => {
      enable();
      speech.readMessage('7', 'Nur ein kurzer Satz hier.');
      await settle();
      await play(calls[0]);
      context().sources[0].onended?.();
      await settle();

      expect(speech.messageSpoken()).toBeNull();
      expect(context().closed).toBe(true);
    });

    it('stops when an answer begins without a prepared question, so the two never run into one another', async () => {
      enable();
      speech.readMessage('7', TEXT);
      await settle();

      turns.answerEvents.next({ kind: 'begin' });
      turns.answerEvents.next({ kind: 'text', text: 'Eine neue Antwort kommt jetzt. ' });
      await settle();

      expect(speech.messageSpoken()).toBeNull();
      expect(calls.map((call) => call.text)).toEqual([FIRST]);
    });
  });

  describe('speakGreetingAutomatically', () => {
    const FIRST = 'Guten Morgen, schön dass du da bist.';
    const SECOND = 'Drei neue Notizen warten auf dich.';

    it('speaks the greeting without a click once the audio really runs, and does not count as an answer', async () => {
      enable();

      const started = speech.speakGreetingAutomatically(FIRST + ' ' + SECOND);
      await settle();

      expect(await started).toBe(true);
      expect(calls.map((call) => call.text)).toEqual([FIRST]);
      expect(speech.greetingSpoken()).toBe(true);
      expect(speech.answering()).toBe(false);
      expect(context().state).toBe('running');
    });

    it('gives up at once and closes the audio when the browser keeps it suspended, and does not wait for a later gesture', async () => {
      enable();
      FakeAudioContext.staySuspended = true;

      const started = await speech.speakGreetingAutomatically(FIRST);
      await settle();

      expect(started).toBe(false);
      expect(synthesize).not.toHaveBeenCalled();
      expect(context().closed).toBe(true);
      expect(speech.greetingSpoken()).toBe(false);
    });

    it('gives up when the browser does not resume the audio in time, and speaks nothing later when it resumes after all', async () => {
      enable();
      FakeAudioContext.resumeHangs = true;

      const started = speech.speakGreetingAutomatically(FIRST);
      await vi.advanceTimersByTimeAsync(AssistantSpeech.AUDIO_RESUME_WAIT_MS);

      expect(await started).toBe(false);
      expect(context().closed).toBe(true);
      await vi.advanceTimersByTimeAsync(60_000);
      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.greetingSpoken()).toBe(false);
    });

    it.each([
      ['the switch for spoken replies is off', { ...READY, spokenReplies: false }],
      ['the voice is not ready', { ...READY, ready: false, reason: 'VoiceNotInstalled' }],
    ])('opens no audio when %s', async (_name, status) => {
      enable(status);

      expect(await speech.speakGreetingAutomatically(FIRST)).toBe(false);

      expect(FakeAudioContext.instances).toEqual([]);
      expect(synthesize).not.toHaveBeenCalled();
    });

    it('speaks nothing when the speech was stopped while the audio was still opening', async () => {
      enable();

      const started = speech.speakGreetingAutomatically(FIRST);
      speech.stop();

      expect(await started).toBe(false);
      await settle();
      expect(synthesize).not.toHaveBeenCalled();
      expect(speech.greetingSpoken()).toBe(false);
    });

    it('leaves nothing open for a text of white space only', async () => {
      enable();

      expect(await speech.speakGreetingAutomatically('   ')).toBe(false);

      expect(context().closed).toBe(true);
    });
  });

  describe('sample', () => {
    it('speaks one fixed sentence in the page language when the voice is ready, even with the switch off, and releases the audio', async () => {
      enable({ ...READY, spokenReplies: false });
      language.set('it');

      speech.sample('Ciao, questa è la prova.');
      await settle();

      expect(calls.map((call) => [call.text, call.language])).toEqual([['Ciao, questa è la prova.', 'it']]);
      await play(calls[0]);
      expect(speech.speaking()).toBe(true);
      expect(speech.answering()).toBe(false);
      context().sources[0].onended?.();
      await settle();
      expect(context().closed).toBe(true);
      expect(speech.speaking()).toBe(false);
    });

    it('does nothing when the voice is not ready', async () => {
      enable({ ...READY, ready: false, reason: 'VoiceNotInstalled' });

      speech.sample('Hallo');
      await settle();

      expect(synthesize).not.toHaveBeenCalled();
      expect(FakeAudioContext.instances).toEqual([]);
    });

    it('shows the translated failure when the sample fails', async () => {
      enable();
      speech.sample('Hallo');
      await settle();
      const body = Uint8Array.from([...'{"kind":"VoiceNotInstalled"}'].map((character) => character.charCodeAt(0))).buffer;
      calls[0].answer.error(new HttpErrorResponse({ status: 409, error: body }));
      await settle();

      expect(speech.failureKey()).toBe('speech.voice-error.voice-not-installed');
    });
  });

  it('tells while the state of the voice is being asked', () => {
    speech.refresh();
    expect(speech.refreshing()).toBe(true);

    statusAnswer.next(READY);
    expect(speech.refreshing()).toBe(false);

    speech.refresh();
    statusAnswer.error(new Error('x'));
    expect(speech.refreshing()).toBe(false);
    expect(speech.status()).toBeNull();
  });

  describe('when a synthesis fails', () => {
    beforeEach(() => enable());

    const failWith = async (status: number, kind: string | null): Promise<void> => {
      speech.prepare();
      await say(SENTENCE_ONE + SENTENCE_TWO + 'x');
      const body = kind === null ? null : Uint8Array.from([...`{"kind":"${kind}"}`].map((character) => character.charCodeAt(0))).buffer;
      calls[0].answer.error(new HttpErrorResponse({ status, error: body }));
      await settle();
    };

    it.each([
      [429, 'Busy', 'speech.voice-error.busy'],
      [409, 'VoiceNotInstalled', 'speech.voice-error.voice-not-installed'],
      [409, 'NotConfigured', 'speech.voice-error.not-configured'],
      [502, 'Unreachable', 'speech.voice-error.unreachable'],
      [0, null, 'errors.unreachable'],
    ])('stops, asks for no more, and shows the translated text of %s %s', async (status, kind, key) => {
      await failWith(status, kind);

      expect(speech.failureKey()).toBe(key);
      expect(calls).toHaveLength(1);
      expect(context().closed).toBe(true);
      expect(speech.speaking()).toBe(false);
    });

    it('does not repeat the request and shows nothing for a 401 (the sign-in page takes over)', async () => {
      await failWith(401, null);

      expect(speech.failureKey()).toBeNull();
      expect(calls).toHaveLength(1);
    });

    it('clears the failure when the next question is prepared', async () => {
      await failWith(429, 'Busy');
      speech.prepare();

      expect(speech.failureKey()).toBeNull();
    });
  });
});
