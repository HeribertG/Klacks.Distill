// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The start greeting of the assistant: a small friendly sentence at the assistant bar when the page is opened signed in. start
 * asks the API once per page view (not again after a new sign-in in the same view, and a reload or a new tab asks again: the
 * server decides what is full and what is short); it sends the interface language and the mark of the last look at the dashboard
 * (read only, never written, and only when the browser holds a readable one). The answer is waited for at most 10 seconds; a
 * failure, a timeout or the answer "switched off" (204) shows nothing. A greeting with model text shows exactly that text; any other
 * greeting is built here from the day part, the kind and the facts out of the fixed texts of the language in use, so it follows a
 * change of the language. The text is plain text: it is only ever put into the page by interpolation, never as markup or as a link.
 * The bubble closes by dismiss (the close icon, Esc, typing, asking, and opening the overlay, which then shows the greeting as its
 * first line; dismiss does not stop a voice that is reading it, stopSpeaking does); it is never stored in the thread. It also closes
 * by itself 15 seconds after it is shown, counted again after the voice stopped reading it, but never while the voice reads it or is
 * about to, never while it asks something (the welcome's question or the reminder of the channel guide), and never while the
 * pointer is over the bubble or the focus is inside it (pointerOver, focusWithin); when both have left, the full time counts again. The voice reads it
 * on a click (speak). It also starts by itself, once, when the greeting arrives with its bubble open, but only when the browser reports
 * a user activation on this page (a click such as "Sign in" in the same view; none after a reload, and none in a browser without
 * user activation), spoken replies are on and the voice is ready (the state of the voice is waited for while it is still being asked),
 * and the audio really runs; otherwise it stays text with the play icon and never waits for a later gesture. reset (the bar goes
 * away) forgets the greeting and cancels a waiting request. A welcome that names the AI as the first step is dropped (bubble and the
 * overlay's first line) as soon as a state of the channel guide that the server sent after the welcome says the AI is ready (a state
 * known before is not trusted, it may be out of date), and a voice reading it stops, so it never shows an out-of-date step after the
 * owner saved a key in the same page view.
 * @param text - The sentence to show, null while there is no greeting
 * @param shownUtc - When the greeting arrived (UTC ISO 8601, the time of this browser), null while there is no greeting
 * @param bubbleOpen - The bubble at the bar is shown
 * @param canSpeak - A greeting exists and the voice is ready with the switch for spoken replies on
 * @param speaking - The greeting is being read aloud
 * @param ownerAtBubble - The pointer is over the bubble or the focus is inside it, so it does not close by itself; dismiss,
 *   reset and dropping the greeting clear it
 * @param guideStep - The first step a welcome names, which the bubble offers to lead the owner to; null for any other greeting and
 *   after declineGuide ("later"), which holds until reset, also when the bar is folded and unfolded
 * @param channelReminder - A full greeting carries the reminder of the channel guide (ContinueChannelSetup), shown apart from the
 *   sentence (never read aloud, never sent to the model); false after declineReminder ("later") until reset
 */
import { computed, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { TranslateService } from '@ngx-translate/core';
import { catchError, of, Subscription, timeout } from 'rxjs';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { START_GREETING_HIDE_AFTER_MS, START_GREETING_WAIT_MS } from '../../domain/constants/start-greeting.constants';
import { greetingPartsOf, nextGreetingVariant } from '../../domain/helpers/start-greeting-template.helper';
import { seenMarkOf } from '../../domain/helpers/seen-mark.helper';
import { ShownGreeting } from '../../domain/models/assistant/shown-greeting.interface';
import { StartGreetingAnswer } from '../../domain/models/assistant/start-greeting-answer.interface';
import { StartGreetingRequest } from '../../domain/models/assistant/start-greeting-request.interface';
import { GreetingFirstStep } from '../../domain/models/assistant/greeting-first-step.type';
import { GuidedFirstStep } from '../../domain/models/assistant/guided-first-step.type';
import { isWelcomeStep } from '../../domain/helpers/greeting-welcome-step.helper';
import { DataStartGreetingService } from '../../infrastructure/api/data-start-greeting.service';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { ChannelSetupGuideService } from '../channel-setup/channel-setup-guide.service';
import { LanguageService } from '../preferences/language.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { USER_ACTIVATION } from './user-activation.token';
import { AssistantSpeechService } from './assistant-speech.service';
import { AssistantTurnService } from './assistant-turn.service';

const GREETING_PART_SEPARATOR = ' ';
const COUNT_PARAMETER = 'count';
const CHANNEL_REMINDER_STEP: GreetingFirstStep = 'ContinueChannelSetup';
const AI_STEP: GreetingFirstStep = 'ConnectAi';

@Injectable({ providedIn: 'root' })
export class StartGreetingService {
  private readonly api = inject(DataStartGreetingService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly translate = inject(TranslateService);
  private readonly language = inject(LanguageService);
  private readonly turns = inject(AssistantTurnService);
  private readonly speech = inject(AssistantSpeechService);
  private readonly clock = inject(CLOCK);
  private readonly wait = inject(WAIT);
  private readonly hasUserActivation = inject(USER_ACTIVATION);
  private readonly channelGuide = inject(ChannelSetupGuideService);
  private readonly shown = signal<ShownGreeting | null>(null);
  private readonly bubble = signal(false);
  private readonly languageLoaded = toSignal(this.translate.onLangChange, { initialValue: null });
  private readonly autoSpeakPending = signal(false);
  private readonly pointerInside = signal(false);
  private readonly focusInside = signal(false);
  private readonly guideDeclined = signal(false);
  private readonly reminderDeclined = signal(false);
  private requested = false;
  private dismissed = false;
  private autoSpeaking = false;
  private request: Subscription | null = null;

  readonly bubbleOpen = this.bubble.asReadonly();
  readonly text = computed(() => {
    this.languageLoaded();
    this.language.language();
    const greeting = this.shown();
    return greeting === null ? null : this.sentenceOf(greeting);
  });
  readonly shownUtc = computed(() => this.shown()?.shownUtc ?? null);
  readonly canSpeak = computed(() => this.text() !== null && this.speech.enabled());
  readonly speaking = this.speech.greetingSpoken;
  readonly guideStep = computed<GuidedFirstStep | null>(() => {
    const answer = this.shown()?.answer;
    const step = answer?.facts.firstStep;
    if (this.guideDeclined() || answer === undefined || answer.kind === 'Short' || !isWelcomeStep(step)) return null;
    return step;
  });
  readonly channelReminder = computed(() => {
    const answer = this.shown()?.answer;
    return !this.reminderDeclined() && answer?.kind === 'Full' && answer.facts.firstStep === CHANNEL_REMINDER_STEP;
  });

  readonly ownerAtBubble = computed(() => this.pointerInside() || this.focusInside());

  private readonly hidesByItself = computed(
    () =>
      this.bubble() &&
      this.text() !== null &&
      !this.speaking() &&
      !this.autoSpeakPending() &&
      !this.ownerAtBubble() &&
      this.guideStep() === null &&
      !this.channelReminder(),
  );

  constructor() {
    effect(() => {
      if (this.turns.overlayOpen()) untracked(() => this.dismiss());
    });
    effect((onCleanup) => {
      if (!this.hidesByItself()) return;
      const hiding = this.wait(START_GREETING_HIDE_AFTER_MS).subscribe(() => this.dismiss());
      onCleanup(() => hiding.unsubscribe());
    });
    effect(() => {
      if (!this.autoSpeakPending() || this.speech.refreshing()) return;
      untracked(() => this.autoSpeak());
    });
    effect(() => {
      const overview = this.channelGuide.overview();
      const shown = this.shown();
      if (overview === shown?.guideState || overview?.aiReady !== true || shown?.answer.facts.firstStep !== AI_STEP) return;
      untracked(() => this.forget());
    });
  }

  start(): void {
    if (this.requested) return;
    this.requested = true;
    this.request = this.api
      .welcome(this.requestBody())
      .pipe(
        timeout(START_GREETING_WAIT_MS),
        catchError(() => of(null)),
      )
      .subscribe((answer) => {
        this.request = null;
        if (answer !== null) this.accept(answer);
      });
  }

  dismiss(): void {
    this.dismissed = true;
    this.bubble.set(false);
    this.autoSpeakPending.set(false);
    this.clearAttention();
  }

  pointerOver(inside: boolean): void {
    this.pointerInside.set(inside);
  }

  focusWithin(inside: boolean): void {
    this.focusInside.set(inside);
  }

  speak(): void {
    const text = this.text();
    if (text !== null) this.speech.speakGreeting(text);
  }

  declineGuide(): void {
    this.guideDeclined.set(true);
  }

  declineReminder(): void {
    this.reminderDeclined.set(true);
  }

  stopSpeaking(): void {
    this.speech.stop();
  }

  reset(): void {
    this.request?.unsubscribe();
    this.request = null;
    this.shown.set(null);
    this.bubble.set(false);
    this.autoSpeakPending.set(false);
    this.guideDeclined.set(false);
    this.reminderDeclined.set(false);
    this.dismissed = false;
    this.clearAttention();
  }

  private forget(): void {
    if (this.autoSpeaking || this.speech.greetingSpoken()) this.speech.stop();
    this.shown.set(null);
    this.bubble.set(false);
    this.autoSpeakPending.set(false);
    this.clearAttention();
  }

  private clearAttention(): void {
    this.pointerInside.set(false);
    this.focusInside.set(false);
  }

  private accept(answer: StartGreetingAnswer): void {
    const variant = nextGreetingVariant(this.storage.read(StorageKeys.GREETING_VARIANT));
    if (answer.kind === 'Full' && !this.hasModelText(answer)) this.storage.write(StorageKeys.GREETING_VARIANT, variant);
    this.shown.set({ answer, variant, guideState: this.channelGuide.overview(), shownUtc: new Date(this.clock()).toISOString() });
    this.bubble.set(!this.dismissed && !this.turns.overlayOpen());
    this.autoSpeakPending.set(this.bubble() && this.hasUserActivation());
  }

  private autoSpeak(): void {
    this.autoSpeakPending.set(false);
    const text = this.text();
    if (text === null || !this.bubble() || !this.speech.enabled()) return;
    this.autoSpeaking = true;
    void this.speech.speakGreetingAutomatically(text).finally(() => (this.autoSpeaking = false));
  }

  private hasModelText(answer: StartGreetingAnswer): boolean {
    return answer.source === 'Model' && (answer.text?.trim() ?? '') !== '';
  }

  private sentenceOf(greeting: ShownGreeting): string {
    if (this.hasModelText(greeting.answer)) return (greeting.answer.text ?? '').trim();
    return greetingPartsOf(greeting.answer, greeting.variant)
      .map((part) => this.translate.instant(part.key, { [COUNT_PARAMETER]: part.count }))
      .join(GREETING_PART_SEPARATOR);
  }

  private requestBody(): StartGreetingRequest {
    const language = this.language.language();
    const mark = seenMarkOf(this.storage.read(StorageKeys.NOTES_SEEN_UNTIL), this.clock());
    return mark.remembered ? { language, sinceUtc: new Date(mark.sinceMs).toISOString() } : { language };
  }
}
