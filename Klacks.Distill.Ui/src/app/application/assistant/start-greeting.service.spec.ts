// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal, WritableSignal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { finalize, Subject } from 'rxjs';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { START_GREETING_HIDE_AFTER_MS, START_GREETING_WAIT_MS } from '../../domain/constants/start-greeting.constants';
import { StartGreetingAnswer } from '../../domain/models/assistant/start-greeting-answer.interface';
import { ChannelSetupOverview } from '../../domain/models/channel-setup/channel-setup-overview.interface';
import { StartGreetingRequest } from '../../domain/models/assistant/start-greeting-request.interface';
import { DataStartGreetingService } from '../../infrastructure/api/data-start-greeting.service';
import { channelSetupOverviewOf } from '../../testing/channel-setup.testing';
import { factsOf, startGreetingOf } from '../../testing/start-greeting.testing';
import { englishTranslation, useEnglish } from '../../testing/translation.testing';
import { ChannelSetupGuideService } from '../channel-setup/channel-setup-guide.service';
import { CLOCK } from '../polling/clock.token';
import { LanguageService } from '../preferences/language.service';
import { AssistantSpeechService } from './assistant-speech.service';
import { AssistantTurnService } from './assistant-turn.service';
import { USER_ACTIVATION } from './user-activation.token';
import { StartGreetingService } from './start-greeting.service';

const NOW = Date.UTC(2026, 11, 3, 9, 0, 0);
const SEEN_MARK = '2026-12-02T18:30:00.000Z';
const MARKUP = '<b>Hello</b> <a href="https://example.com">click</a> <img src=x onerror=alert(1)>';

describe('StartGreetingService', () => {
  let greeting: StartGreetingService;
  let overlayOpen: WritableSignal<boolean>;
  let speechEnabled: WritableSignal<boolean>;
  let speaking: WritableSignal<boolean>;
  let speakGreeting: ReturnType<typeof vi.fn>;
  let speakAutomatically: ReturnType<typeof vi.fn>;
  let refreshing: WritableSignal<boolean>;
  let activated: boolean;
  let stop: ReturnType<typeof vi.fn>;
  let bodies: StartGreetingRequest[];
  let answers: Subject<StartGreetingAnswer | null>[];
  let cancelled: number;
  let guideOverview: WritableSignal<ChannelSetupOverview | null>;

  const arrive = (answer: StartGreetingAnswer | null): void => {
    answers[answers.length - 1].next(answer);
    TestBed.tick();
  };

  beforeEach(() => {
    vi.useFakeTimers();
    globalThis.localStorage.clear();
    bodies = [];
    answers = [];
    cancelled = 0;
    guideOverview = signal<ChannelSetupOverview | null>(null);
    overlayOpen = signal(false);
    speechEnabled = signal(true);
    speaking = signal(false);
    speakGreeting = vi.fn();
    speakAutomatically = vi.fn(async () => true);
    refreshing = signal(false);
    activated = false;
    stop = vi.fn();
    TestBed.configureTestingModule({
      providers: [
        englishTranslation(),
        { provide: CLOCK, useValue: () => NOW },
        {
          provide: DataStartGreetingService,
          useValue: {
            welcome: (body: StartGreetingRequest) => {
              bodies.push(body);
              const answer = new Subject<StartGreetingAnswer | null>();
              answers.push(answer);
              return answer.pipe(finalize(() => cancelled++));
            },
          },
        },
        { provide: AssistantTurnService, useValue: { overlayOpen } },
        { provide: ChannelSetupGuideService, useValue: { overview: guideOverview } },
        { provide: USER_ACTIVATION, useValue: () => activated },
        {
          provide: AssistantSpeechService,
          useValue: { enabled: speechEnabled, greetingSpoken: speaking, refreshing, speakGreeting, speakGreetingAutomatically: speakAutomatically, stop },
        },
      ],
    });
    useEnglish();
    TestBed.inject(LanguageService).setLanguage('en');
    greeting = TestBed.inject(StartGreetingService);
    TestBed.tick();
  });

  afterEach(() => {
    vi.useRealTimers();
    globalThis.localStorage.clear();
    TestBed.resetTestingModule();
  });

  it('is empty until the API has answered', () => {
    expect(greeting.text()).toBeNull();
    expect(greeting.bubbleOpen()).toBe(false);
    expect(greeting.canSpeak()).toBe(false);
  });

  describe('the request', () => {
    it('sends the interface language and the mark of the last look when the browser holds a readable one', () => {
      globalThis.localStorage.setItem(StorageKeys.NOTES_SEEN_UNTIL, SEEN_MARK);

      greeting.start();

      expect(bodies).toEqual([{ language: 'en', sinceUtc: SEEN_MARK }]);
    });

    it.each([[null], ['yesterday'], ['2026-12-02']])('sends no mark for the stored value %j (the API would refuse a value that is no time)', (stored) => {
      if (stored !== null) globalThis.localStorage.setItem(StorageKeys.NOTES_SEEN_UNTIL, stored);

      greeting.start();

      expect(bodies).toEqual([{ language: 'en' }]);
    });

    it('sends a mark in the future as now, like the dashboard', () => {
      globalThis.localStorage.setItem(StorageKeys.NOTES_SEEN_UNTIL, '2027-01-01T00:00:00.000Z');

      greeting.start();

      expect(bodies).toEqual([{ language: 'en', sinceUtc: new Date(NOW).toISOString() }]);
    });

    it('never writes the mark of the dashboard', () => {
      globalThis.localStorage.setItem(StorageKeys.NOTES_SEEN_UNTIL, SEEN_MARK);
      greeting.start();
      arrive(startGreetingOf());

      expect(globalThis.localStorage.getItem(StorageKeys.NOTES_SEEN_UNTIL)).toBe(SEEN_MARK);
    });

    it('asks once per page view, also after the greeting was forgotten by a sign-out', () => {
      greeting.start();
      greeting.start();
      greeting.reset();
      greeting.start();

      expect(bodies).toHaveLength(1);
    });

    it('shows nothing when the greeting is switched off (204)', () => {
      greeting.start();
      arrive(null);

      expect(greeting.text()).toBeNull();
      expect(greeting.bubbleOpen()).toBe(false);
    });

    it('shows nothing and does not wait longer than 10 seconds', () => {
      greeting.start();

      vi.advanceTimersByTime(START_GREETING_WAIT_MS - 1);
      expect(cancelled).toBe(0);
      vi.advanceTimersByTime(1);
      TestBed.tick();

      expect(cancelled).toBe(1);
      expect(greeting.text()).toBeNull();
      expect(greeting.bubbleOpen()).toBe(false);
    });

    it('shows nothing when the request fails', () => {
      greeting.start();
      answers[0].error(new Error('down'));
      TestBed.tick();

      expect(greeting.text()).toBeNull();
    });

    it('cancels the waiting request when the greeting is forgotten', () => {
      greeting.start();
      greeting.reset();
      expect(cancelled).toBe(1);
    });
  });

  describe('the sentence', () => {
    it('is exactly the text of the model, trimmed, and stores no opening', () => {
      greeting.start();
      arrive(startGreetingOf({ source: 'Model', text: '  Good morning. 3 new notes came in.  ' }));

      expect(greeting.text()).toBe('Good morning. 3 new notes came in.');
      expect(globalThis.localStorage.getItem(StorageKeys.GREETING_VARIANT)).toBeNull();
    });

    it('keeps markup and links of the model as plain characters, untouched', () => {
      greeting.start();
      arrive(startGreetingOf({ source: 'Model', text: MARKUP }));

      expect(greeting.text()).toBe(MARKUP);
    });

    it('is built from the texts of the language for a template, with the heaviest facts', () => {
      greeting.start();
      arrive(startGreetingOf({ daypart: 'Morning', facts: factsOf({ dueToday: 2, newNotes: 1 }) }));

      expect(greeting.text()).toBe('Good morning. Let us see what came in overnight. 2 deadlines are due today. 1 new note since your last visit.');
    });

    it('is built for a model greeting that came without text, as a template would', () => {
      greeting.start();
      arrive(startGreetingOf({ source: 'Model', text: '   ' }));

      expect(greeting.text()).toBe('Good morning. Let us see what came in overnight. Nothing urgent is open right now.');
    });

    it('is the one line "welcome back" for a short greeting', () => {
      greeting.start();
      arrive(startGreetingOf({ kind: 'Short' }));

      expect(greeting.text()).toBe('Welcome back.');
    });

    it('takes the opening after the stored one, remembers it, and starts again after the last', () => {
      globalThis.localStorage.setItem(StorageKeys.GREETING_VARIANT, '0');
      greeting.start();
      arrive(startGreetingOf());

      expect(greeting.text()).toContain('A quick look at the new day?');
      expect(globalThis.localStorage.getItem(StorageKeys.GREETING_VARIANT)).toBe('1');
    });

    it('starts again with the first opening after the third', () => {
      globalThis.localStorage.setItem(StorageKeys.GREETING_VARIANT, '2');
      greeting.start();
      arrive(startGreetingOf());

      expect(greeting.text()).toContain('Let us see what came in overnight.');
      expect(globalThis.localStorage.getItem(StorageKeys.GREETING_VARIANT)).toBe('0');
    });

    it('does not use up an opening for a short greeting', () => {
      greeting.start();
      arrive(startGreetingOf({ kind: 'Short' }));

      expect(globalThis.localStorage.getItem(StorageKeys.GREETING_VARIANT)).toBeNull();
    });

    it('follows a change of the interface language, for a template', async () => {
      greeting.start();
      arrive(startGreetingOf({ kind: 'Short' }));

      TestBed.inject(TranslateService).use('de');
      TestBed.tick();

      expect(greeting.text()).toBe('Willkommen zurück.');
    });
  });

  describe('the bubble', () => {
    beforeEach(() => {
      greeting.start();
      arrive(startGreetingOf({ kind: 'Short' }));
    });

    it('opens when the greeting arrives', () => {
      expect(greeting.bubbleOpen()).toBe(true);
    });

    it('keeps the time the greeting arrived for the overlay line', () => {
      expect(greeting.shownUtc()).toBe(new Date(NOW).toISOString());

      greeting.reset();

      expect(greeting.shownUtc()).toBeNull();
    });

    it('closes on dismiss and keeps the sentence for the overlay line, which is shown even later', () => {
      greeting.dismiss();

      expect(greeting.bubbleOpen()).toBe(false);
      expect(greeting.text()).toBe('Welcome back.');
    });

    it('does not end a voice that reads the greeting when it closes', () => {
      speaking.set(true);
      greeting.dismiss();

      expect(stop).not.toHaveBeenCalled();
    });

    it('closes for good when the overlay opens, and does not come back when the overlay closes', () => {
      overlayOpen.set(true);
      TestBed.tick();
      expect(greeting.bubbleOpen()).toBe(false);

      overlayOpen.set(false);
      TestBed.tick();

      expect(greeting.bubbleOpen()).toBe(false);
      expect(greeting.text()).toBe('Welcome back.');
    });

    it('closes by itself after a while and keeps the sentence for the overlay line', () => {
      vi.advanceTimersByTime(START_GREETING_HIDE_AFTER_MS - 1);
      TestBed.tick();
      expect(greeting.bubbleOpen()).toBe(true);

      vi.advanceTimersByTime(1);
      TestBed.tick();

      expect(greeting.bubbleOpen()).toBe(false);
      expect(greeting.text()).toBe('Welcome back.');
    });

    it('stays while the voice reads it and closes the full time after the voice stopped', () => {
      speaking.set(true);
      TestBed.tick();
      vi.advanceTimersByTime(START_GREETING_HIDE_AFTER_MS * 2);
      TestBed.tick();
      expect(greeting.bubbleOpen()).toBe(true);

      speaking.set(false);
      TestBed.tick();
      vi.advanceTimersByTime(START_GREETING_HIDE_AFTER_MS - 1);
      TestBed.tick();
      expect(greeting.bubbleOpen()).toBe(true);
      vi.advanceTimersByTime(1);
      TestBed.tick();

      expect(greeting.bubbleOpen()).toBe(false);
    });
  });

  describe('while the owner is at the bubble', () => {
    beforeEach(() => {
      greeting.start();
      arrive(startGreetingOf({ kind: 'Short' }));
    });

    it.each([
      ['the pointer is over it', (inside: boolean) => greeting.pointerOver(inside)],
      ['the focus is inside it', (inside: boolean) => greeting.focusWithin(inside)],
    ])('does not close while %s and closes the full time after it left', (_, at) => {
      vi.advanceTimersByTime(START_GREETING_HIDE_AFTER_MS - 1);
      at(true);
      TestBed.tick();
      vi.advanceTimersByTime(START_GREETING_HIDE_AFTER_MS * 2);
      TestBed.tick();
      expect(greeting.bubbleOpen()).toBe(true);

      at(false);
      TestBed.tick();
      vi.advanceTimersByTime(START_GREETING_HIDE_AFTER_MS - 1);
      TestBed.tick();
      expect(greeting.bubbleOpen()).toBe(true);
      vi.advanceTimersByTime(1);
      TestBed.tick();

      expect(greeting.bubbleOpen()).toBe(false);
    });

    it('keeps waiting while the focus is still inside after the pointer left', () => {
      greeting.pointerOver(true);
      greeting.focusWithin(true);
      greeting.pointerOver(false);
      TestBed.tick();
      vi.advanceTimersByTime(START_GREETING_HIDE_AFTER_MS * 2);
      TestBed.tick();

      expect(greeting.bubbleOpen()).toBe(true);
    });
  });

  it.each([
    ['the welcome asks to lead to the AI', factsOf({ firstStep: 'ConnectAi' })],
    ['the reminder of the channel guide', factsOf({ firstStep: 'ContinueChannelSetup', newNotes: 2 })],
  ])('does not close by itself while %s', (_, facts) => {
    greeting.start();
    arrive(startGreetingOf({ facts }));

    vi.advanceTimersByTime(START_GREETING_HIDE_AFTER_MS * 2);
    TestBed.tick();

    expect(greeting.bubbleOpen()).toBe(true);
  });

  it('does not open the bubble for a greeting that arrives after the owner started to type or ask', () => {
    greeting.start();
    greeting.dismiss();
    arrive(startGreetingOf({ kind: 'Short' }));

    expect(greeting.bubbleOpen()).toBe(false);
    expect(greeting.text()).toBe('Welcome back.');
  });

  it('does not open the bubble for a greeting that arrives while the overlay is open', () => {
    greeting.start();
    overlayOpen.set(true);
    TestBed.tick();
    arrive(startGreetingOf({ kind: 'Short' }));

    expect(greeting.bubbleOpen()).toBe(false);
    expect(greeting.text()).toBe('Welcome back.');
  });

  it.each([
    ['dismiss', (): void => greeting.dismiss()],
    ['reset', (): void => greeting.reset()],
  ])('%s forgets that the owner was at the bubble', (_, end) => {
    greeting.start();
    arrive(startGreetingOf({ kind: 'Short' }));
    greeting.pointerOver(true);
    greeting.focusWithin(true);
    expect(greeting.ownerAtBubble()).toBe(true);

    end();

    expect(greeting.ownerAtBubble()).toBe(false);
  });

  it('forgets the greeting when the bar goes away', () => {
    greeting.start();
    arrive(startGreetingOf({ kind: 'Short' }));

    greeting.reset();

    expect(greeting.text()).toBeNull();
    expect(greeting.bubbleOpen()).toBe(false);
  });

  describe('the voice by itself', () => {
    const open = (): void => {
      greeting.start();
      arrive(startGreetingOf({ kind: 'Short' }));
    };

    it('reads the greeting once when the page has a user activation, the voice is ready and the bubble opens', () => {
      activated = true;

      open();

      expect(speakAutomatically).toHaveBeenCalledExactlyOnceWith('Welcome back.');
      TestBed.tick();
      expect(speakAutomatically).toHaveBeenCalledOnce();
    });

    it('stays text with the play icon when the browser reports no user activation (a reload, Safari, older browsers)', () => {
      open();

      expect(speakAutomatically).not.toHaveBeenCalled();
      expect(greeting.canSpeak()).toBe(true);
    });

    it('stays silent when the voice is not ready or the switch for spoken replies is off', () => {
      activated = true;
      speechEnabled.set(false);

      open();

      expect(speakAutomatically).not.toHaveBeenCalled();
    });

    it('waits while the state of the voice is being asked, and then reads', () => {
      activated = true;
      refreshing.set(true);
      speechEnabled.set(false);
      open();
      expect(speakAutomatically).not.toHaveBeenCalled();

      speechEnabled.set(true);
      refreshing.set(false);
      TestBed.tick();

      expect(speakAutomatically).toHaveBeenCalledExactlyOnceWith('Welcome back.');
    });

    it('does not read when the state of the voice comes back not ready, and does not try again later', () => {
      activated = true;
      refreshing.set(true);
      speechEnabled.set(false);
      open();

      refreshing.set(false);
      TestBed.tick();
      speechEnabled.set(true);
      TestBed.tick();

      expect(speakAutomatically).not.toHaveBeenCalled();
    });

    it('does not read a greeting whose bubble is not open: closed by typing before it arrived, or the overlay open', () => {
      activated = true;
      greeting.start();
      greeting.dismiss();
      arrive(startGreetingOf({ kind: 'Short' }));

      expect(speakAutomatically).not.toHaveBeenCalled();
    });

    it('does not read when the owner closes the bubble while the state of the voice is still being asked', () => {
      activated = true;
      refreshing.set(true);
      open();
      greeting.dismiss();

      refreshing.set(false);
      TestBed.tick();

      expect(speakAutomatically).not.toHaveBeenCalled();
    });

    it('reads a greeting of the model with its own text', () => {
      activated = true;
      greeting.start();
      arrive(startGreetingOf({ source: 'Model', text: 'Hello there.' }));
      expect(speakAutomatically).toHaveBeenCalledExactlyOnceWith('Hello there.');
    });
  });

  describe('the voice', () => {
    beforeEach(() => {
      greeting.start();
      arrive(startGreetingOf({ kind: 'Short' }));
    });

    it('reads the sentence only on speak, never by itself', () => {
      expect(speakGreeting).not.toHaveBeenCalled();

      greeting.speak();

      expect(speakGreeting).toHaveBeenCalledExactlyOnceWith('Welcome back.');
    });

    it('can speak only while the voice is ready and the switch is on', () => {
      expect(greeting.canSpeak()).toBe(true);

      speechEnabled.set(false);

      expect(greeting.canSpeak()).toBe(false);
    });

    it('ends the voice on stopSpeaking', () => {
      greeting.stopSpeaking();

      expect(stop).toHaveBeenCalledOnce();
    });
  });

  describe('a welcome that names the AI as the first step', () => {
    it('is dropped, also from the overlay, once the state of the guide says the AI is ready', () => {
      greeting.start();
      arrive(startGreetingOf({ facts: factsOf({ firstStep: 'ConnectAi' }) }));
      expect(greeting.text()).not.toBeNull();

      guideOverview.set(channelSetupOverviewOf({ aiReady: false }));
      TestBed.tick();
      expect(greeting.text()).not.toBeNull();

      guideOverview.set(channelSetupOverviewOf({ aiReady: true }));
      TestBed.tick();

      expect(greeting.text()).toBeNull();
      expect(greeting.bubbleOpen()).toBe(false);
      expect(greeting.guideStep()).toBeNull();
    });

    it('forgets that the owner was at the bubble when it is dropped', () => {
      greeting.start();
      arrive(startGreetingOf({ facts: factsOf({ firstStep: 'ConnectAi' }) }));
      greeting.pointerOver(true);
      greeting.focusWithin(true);

      guideOverview.set(channelSetupOverviewOf({ aiReady: true }));
      TestBed.tick();

      expect(greeting.ownerAtBubble()).toBe(false);
    });

    it('trusts no state of the guide known before the welcome, and stops a voice reading it once a newer one says the AI is ready', () => {
      guideOverview.set(channelSetupOverviewOf({ aiReady: true }));
      greeting.start();
      arrive(startGreetingOf({ facts: factsOf({ firstStep: 'ConnectAi' }) }));
      TestBed.tick();
      expect(greeting.text()).not.toBeNull();

      speaking.set(true);
      guideOverview.set(channelSetupOverviewOf({ aiReady: true }));
      TestBed.tick();

      expect(greeting.text()).toBeNull();
      expect(stop).toHaveBeenCalledOnce();
    });

    it('stops a voice that is still being started when a newer state of the guide says the AI is ready', async () => {
      let started: () => void = () => undefined;
      speakAutomatically.mockImplementation(() => new Promise<boolean>((resolve) => (started = () => resolve(true))));
      activated = true;
      greeting.start();
      arrive(startGreetingOf({ facts: factsOf({ firstStep: 'ConnectAi' }) }));
      TestBed.tick();
      expect(speakAutomatically).toHaveBeenCalledOnce();

      guideOverview.set(channelSetupOverviewOf({ aiReady: true }));
      TestBed.tick();

      expect(stop).toHaveBeenCalledOnce();
      started();
      await Promise.resolve();
    });

    it('keeps every other greeting when the AI is ready', () => {
      greeting.start();
      arrive(startGreetingOf({ facts: factsOf({ firstStep: 'ConnectSource' }) }));

      guideOverview.set(channelSetupOverviewOf({ aiReady: true }));
      TestBed.tick();

      expect(greeting.text()).not.toBeNull();
      expect(greeting.guideStep()).toBe('ConnectSource');
    });
  });

  describe('the offer to lead the owner to the first step', () => {
    it('names the first step of a welcome and none after declineGuide, also while the bubble is closed and open', () => {
      greeting.start();
      arrive(startGreetingOf({ facts: factsOf({ firstStep: 'ConnectAi' }) }));
      expect(greeting.guideStep()).toBe('ConnectAi');

      greeting.declineGuide();
      greeting.dismiss();

      expect(greeting.guideStep()).toBeNull();
    });

    it('forgets the greeting and the declined offer on reset', () => {
      greeting.start();
      arrive(startGreetingOf({ facts: factsOf({ firstStep: 'ConnectSource' }) }));
      greeting.declineGuide();

      greeting.reset();

      expect(greeting.guideStep()).toBeNull();
      expect(greeting.text()).toBeNull();
    });

    it('names no step for a short greeting or a greeting without a first step', () => {
      greeting.start();
      arrive(startGreetingOf({ kind: 'Short', facts: factsOf({ firstStep: 'ConnectSource' }) }));

      expect(greeting.guideStep()).toBeNull();
    });

    it('names no step for the reminder of the channel guide, which is no welcome', () => {
      greeting.start();
      arrive(startGreetingOf({ facts: factsOf({ firstStep: 'ContinueChannelSetup', newNotes: 2 }) }));

      expect(greeting.guideStep()).toBeNull();
    });
  });

  describe('the reminder of the channel guide', () => {
    it('is there for a full greeting with ContinueChannelSetup until declineReminder, also with facts and a text of the model', () => {
      greeting.start();
      arrive(startGreetingOf({ source: 'Model', text: 'Good morning.', facts: factsOf({ firstStep: 'ContinueChannelSetup', newNotes: 2 }) }));
      expect(greeting.channelReminder()).toBe(true);
      expect(greeting.text()).toBe('Good morning.');

      greeting.declineReminder();

      expect(greeting.channelReminder()).toBe(false);
      expect(greeting.text()).toBe('Good morning.');
    });

    it('is not there for a short greeting and not after the greeting was forgotten', () => {
      greeting.start();
      arrive(startGreetingOf({ kind: 'Short', facts: factsOf({ firstStep: 'ContinueChannelSetup' }) }));
      expect(greeting.channelReminder()).toBe(false);

      greeting.reset();
      expect(greeting.channelReminder()).toBe(false);
    });

    it.each(['ConnectAi', 'ConnectSource', 'None'] as const)('is not there for a greeting with the first step %s', (firstStep) => {
      greeting.start();
      arrive(startGreetingOf({ facts: factsOf({ firstStep }) }));

      expect(greeting.channelReminder()).toBe(false);
    });
  });
});
