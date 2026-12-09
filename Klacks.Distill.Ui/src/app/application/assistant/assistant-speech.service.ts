// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the answers of the assistant aloud, sentence by sentence while they stream in. It follows the answer events of the turn
 * service: each piece of text is cut into sentences, each sentence goes to the speech route once (one request in flight, no retry,
 * and only while no decoded piece waits, so the voice service is never flooded) and the audio goes to the playback queue.
 * It speaks only when the voice is ready and the switch for spoken replies is on, only for answers of questions asked in this page
 * view, never for the history. prepare must be called synchronously in the click or key handler that sends a question: it ends
 * old speech and opens the audio (the autoplay policy of the browser); stop ends everything at once. A failed synthesis stops the
 * speech and leaves a translated failure text, never a text from the server. Starting a question, the language change, the end of
 * the answer and any failure release the audio. sample speaks one fixed sentence the same way (the test icon of the settings
 * page); it needs the same click-handler rule as prepare. speakGreeting reads the start greeting the same way, but only when the voice is
 * ready and the switch for spoken replies is on, and it shows the stop icon like an answer; it needs the
 * click-handler rule too. speakGreetingAutomatically reads it without a click, for the case that the browser has allowed it: it needs
 * the same voice state and then waits until the audio really runs; when the browser keeps the audio closed it gives up at once (no
 * waiting for a later gesture) and the greeting stays text with its play icon. A greeting is not an answer for speech interruption:
 * it does not open the microphone. readExplanation reads an explanation text of a page (the speaker of a collapsible explanation)
 * sentence by sentence, whether the explanation is open or closed: it needs only a ready voice, not the switch for spoken replies,
 * and the click-handler rule; it is neither an answer nor the greeting. readMessage reads one finished line of the thread (the
 * round speaker below an answer bubble) sentence by sentence: it needs the same ready voice and the switch for spoken replies as
 * the greeting and the click-handler rule; it ends any other speech first, so one line speaks at a time, and it is neither an
 * answer nor the greeting nor an explanation. An answer that begins without a prepared question ends it too. When a question is
 * prepared with spoken replies switched on while the speech models are still being installed (or will be tried again), the
 * answer stays text, the failure text is the calm hint about the models instead, and the state of the voice is asked again, so
 * the next question speaks once the models are there.
 * @param status - What the voice route said last (ready, switch, voice); null before the first answer or when it failed
 * @param enabled - The voice is ready and the switch for spoken replies is on
 * @param refreshing - The state of the voice is being asked
 * @param speaking - A sentence is being synthesised, decoded or played
 * @param answering - Speaking an answer of the assistant, not the sample sentence and not the start greeting
 * @param greetingSpoken - The start greeting is being read aloud
 * @param explanationSpoken - The id of the explanation being read aloud; null while none is
 * @param messageSpoken - The key of the line of the thread being read aloud; null while none is
 * @param failureKey - i18n key of why the last spoken reply failed; null when it did not
 */
import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subscription } from 'rxjs';
import { HttpErrorResponse } from '@angular/common/http';
import { splitSentences } from '../../domain/helpers/speech-sentence-splitter.helper';
import { speechModelInstallKey } from '../../domain/helpers/speech-model-install-key.helper';
import { synthesisErrorKey, synthesisFailureOf } from '../../domain/helpers/synthesis-failure.helper';
import { AssistantAnswerEvent } from '../../domain/models/assistant/assistant-answer-event.type';
import { UiLanguage } from '../../domain/models/preferences/ui-language.type';
import { VoiceStatus } from '../../domain/models/speech/voice-status.interface';
import { DataSpeechService } from '../../infrastructure/api/data-speech.service';
import { SpeechPlaybackQueueService } from '../../infrastructure/media/speech-playback-queue.service';
import { LanguageService } from '../preferences/language.service';
import { statusOf } from '../shared/http-status.helper';
import { AssistantTurnService } from './assistant-turn.service';

@Injectable({ providedIn: 'root' })
export class AssistantSpeechService {
  private readonly api = inject(DataSpeechService);
  private readonly queue = inject(SpeechPlaybackQueueService);
  private readonly turns = inject(AssistantTurnService);
  private readonly language = inject(LanguageService);

  readonly status = signal<VoiceStatus | null>(null);
  readonly failureKey = signal<string | null>(null);
  readonly refreshing = signal(false);
  readonly enabled = computed(() => this.status()?.ready === true && this.status()?.spokenReplies === true);
  readonly speaking = computed(() => this.fetching() || this.queue.playing() || this.queue.pending() > 0);
  readonly answering = computed(
    () => this.speaking() && !this.sampling() && !this.greeting() && this.explanation() === null && this.message() === null,
  );
  readonly greetingSpoken = computed(() => this.greeting() && this.speaking());
  readonly explanationSpoken = computed(() => (this.speaking() ? this.explanation() : null));
  readonly messageSpoken = computed(() => (this.speaking() ? this.message() : null));

  private readonly fetching = signal(false);
  private readonly sampling = signal(false);
  private readonly greeting = signal(false);
  private readonly explanation = signal<string | null>(null);
  private readonly message = signal<string | null>(null);
  private armed = false;
  private generation = 0;
  private ended = false;
  private buffer = '';
  private waiting: string[] = [];
  private request: Subscription | null = null;
  private inFlightId = 0;
  private requestCounter = 0;
  private lastLanguage: UiLanguage | null = null;
  private statusRequest: Subscription | null = null;

  constructor() {
    this.turns.answerEvents.pipe(takeUntilDestroyed(inject(DestroyRef))).subscribe((event) => this.onAnswer(event));
    this.queue.onIdle(() => this.releaseWhenDone());
    effect(() => {
      const language = this.language.language();
      untracked(() => {
        if (this.lastLanguage !== null && this.lastLanguage !== language) this.stop();
        this.lastLanguage = language;
      });
    });
    effect(() => {
      this.queue.pending();
      untracked(() => this.pump());
    });
  }

  refresh(): void {
    this.statusRequest?.unsubscribe();
    this.refreshing.set(true);
    this.statusRequest = this.api.voiceStatus().subscribe({
      next: (status) => {
        this.status.set(status);
        this.refreshing.set(false);
      },
      error: () => {
        this.status.set(null);
        this.refreshing.set(false);
      },
    });
  }

  sample(text: string): void {
    this.stop();
    this.failureKey.set(null);
    if (this.status()?.ready !== true || !this.queue.prime()) return;
    this.sampling.set(true);
    this.armed = true;
    this.ended = true;
    this.waiting = [text.trim()];
    this.pump();
  }

  speakGreeting(text: string): void {
    this.stop();
    this.failureKey.set(null);
    if (!this.enabled() || !this.queue.prime()) return;
    this.beginGreeting(text);
  }

  async speakGreetingAutomatically(text: string): Promise<boolean> {
    this.stop();
    this.failureKey.set(null);
    if (!this.enabled()) return false;
    const run = this.generation;
    const running = await this.queue.primeRunning();
    if (run !== this.generation) return false;
    if (!running) {
      this.stop();
      return false;
    }
    return this.beginGreeting(text);
  }

  readExplanation(id: string, text: string): void {
    this.stop();
    this.failureKey.set(null);
    if (this.status()?.ready !== true || !this.queue.prime()) return;
    const sentences = this.sentencesOf(text);
    if (sentences.length === 0) {
      this.stop();
      return;
    }
    this.explanation.set(id);
    this.beginSentences(sentences);
  }

  readMessage(key: string, text: string): void {
    this.stop();
    this.failureKey.set(null);
    if (!this.enabled() || !this.queue.prime()) return;
    const sentences = this.sentencesOf(text);
    if (sentences.length === 0) {
      this.stop();
      return;
    }
    this.message.set(key);
    this.beginSentences(sentences);
  }

  prepare(): void {
    this.stop();
    this.failureKey.set(null);
    if (this.enabled()) {
      this.armed = this.queue.prime();
      return;
    }
    const status = this.status();
    const hint = status?.spokenReplies === true ? speechModelInstallKey(status.reason) : null;
    if (hint === null) return;
    this.failureKey.set(hint);
    this.refresh();
  }

  stop(): void {
    this.generation++;
    this.request?.unsubscribe();
    this.request = null;
    this.inFlightId = 0;
    this.fetching.set(false);
    this.waiting = [];
    this.buffer = '';
    this.ended = false;
    this.armed = false;
    this.sampling.set(false);
    this.greeting.set(false);
    this.explanation.set(null);
    this.message.set(null);
    this.queue.stop();
  }

  private beginGreeting(text: string): boolean {
    const sentences = this.sentencesOf(text);
    if (sentences.length === 0) {
      this.stop();
      return false;
    }
    this.greeting.set(true);
    this.beginSentences(sentences);
    return true;
  }

  private beginSentences(sentences: string[]): void {
    this.armed = true;
    this.ended = true;
    this.waiting = sentences;
    this.pump();
  }

  private onAnswer(event: AssistantAnswerEvent): void {
    if (event.kind === 'cancel') {
      this.stop();
      return;
    }
    if (event.kind === 'begin' && this.message() !== null) this.stop();
    if (!this.armed) return;
    if (event.kind === 'begin') {
      this.buffer = '';
      this.waiting = [];
      this.ended = false;
      return;
    }
    if (event.kind === 'text') this.buffer += event.text;
    this.takeSentences(event.kind === 'end');
    if (event.kind === 'end') this.ended = true;
    this.pump();
    this.releaseWhenDone();
  }

  private takeSentences(final: boolean): void {
    const split = splitSentences(this.buffer, final);
    this.buffer = split.rest;
    this.waiting.push(...this.trimmed(split.sentences));
  }

  private sentencesOf(text: string): string[] {
    return this.trimmed(splitSentences(text, true).sentences);
  }

  private trimmed(sentences: readonly string[]): string[] {
    return sentences.map((sentence) => sentence.trim()).filter((sentence) => sentence !== '');
  }

  private pump(): void {
    if (!this.armed || this.inFlightId !== 0 || this.queue.pending() > 0) return;
    const sentence = this.waiting.shift();
    if (sentence === undefined) return;
    const id = ++this.requestCounter;
    this.inFlightId = id;
    this.fetching.set(true);
    const request = this.api.synthesize(sentence, this.language.language()).subscribe({
      next: (wav) => this.onAudio(id, wav),
      error: (error: unknown) => this.onError(id, error),
    });
    if (this.inFlightId === id) this.request = request;
  }

  private onAudio(id: number, wav: ArrayBuffer | null): void {
    if (id !== this.inFlightId) return;
    this.inFlightId = 0;
    this.request = null;
    this.fetching.set(false);
    if (wav !== null) void this.queue.enqueue(wav);
    this.pump();
    this.releaseWhenDone();
  }

  private onError(id: number, error: unknown): void {
    if (id !== this.inFlightId) return;
    const failure = synthesisFailureOf(statusOf(error), error instanceof HttpErrorResponse ? error.error : null);
    this.stop();
    if (failure !== null) this.failureKey.set(synthesisErrorKey(failure));
  }

  private releaseWhenDone(): void {
    if (!this.armed || !this.ended) return;
    if (this.waiting.length > 0 || this.inFlightId !== 0 || this.queue.playing() || this.queue.pending() > 0) return;
    this.stop();
  }
}
