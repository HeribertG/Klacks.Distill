// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { Router } from '@angular/router';
import { Subject } from 'rxjs';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AssistantBarCollapseService } from '../../../application/assistant/assistant-bar-collapse.service';
import { AssistantMicrophoneService } from '../../../application/assistant/assistant-microphone.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { WAIT } from '../../../application/polling/wait.token';
import { StartGreetingAnswer } from '../../../domain/models/assistant/start-greeting-answer.interface';
import { RecognisedSpeech } from '../../../domain/models/speech/recognised-speech.interface';
import { TestPhase } from '../../../domain/models/speech/test-phase.type';
import { AssistantHistoryItem } from '../../../domain/models/assistant/assistant-history-item.interface';
import { AssistantStreamEvent } from '../../../domain/models/assistant/assistant-stream-event.type';
import { DataAssistantStreamService } from '../../../infrastructure/api/data-assistant-stream.service';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { startGreetingOf } from '../../../testing/start-greeting.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantBarComponent } from './assistant-bar.component';

const HISTORY_URL = '/api/assistant/history';
const WELCOME_URL = '/api/assistant/welcome';
const GUIDE_AT_START_URL = '/api/channel-setup/auto-open?atStart=true';
const GRIP_LABEL = 'Move the assistant';
const COLLAPSE_LABEL = 'Collapse the input';
const EXPAND_LABEL = 'Expand the input';
const OFFSET_KEY = 'distill.assistant-bar-offset';
const COLLAPSED_KEY = 'distill.assistant-bar-collapsed';
const VIEWPORT = { width: 1000, height: 800 };
const RAIL_WIDTH = 100;
const HEADER_HEIGHT = 65;
const FOOTER_HEIGHT = 24;
const DEFAULT_ROW = { left: 100, top: 700, right: 900, bottom: 760 };
const DEFAULT_BUBBLE = { left: 846, top: 708, right: 890, bottom: 752 };
const TRANSLATION = /translate\((-?\d+)px, (-?\d+)px\)/;

describe('AssistantBarComponent', () => {
  let fixture: ComponentFixture<AssistantBarComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let turns: AssistantTurnService;
  let release: () => void;
  let welcomeBody: unknown;
  let open: ReturnType<typeof vi.fn>;
  let mic: {
    refresh: ReturnType<typeof vi.fn>;
    toggle: ReturnType<typeof vi.fn>;
    cancel: ReturnType<typeof vi.fn>;
    clearMessage: ReturnType<typeof vi.fn>;
    available: ReturnType<typeof signal<boolean>>;
    phase: ReturnType<typeof signal<TestPhase>>;
    listening: ReturnType<typeof signal<boolean>>;
    level: ReturnType<typeof signal<number>>;
    messageKey: ReturnType<typeof signal<string | null>>;
    transcripts: Subject<RecognisedSpeech>;
  };
  let speech: {
    refresh: ReturnType<typeof vi.fn>;
    prepare: ReturnType<typeof vi.fn>;
    stop: ReturnType<typeof vi.fn>;
    speaking: ReturnType<typeof signal<boolean>>;
    failureKey: ReturnType<typeof signal<string | null>>;
    enabled: ReturnType<typeof signal<boolean>>;
    greetingSpoken: ReturnType<typeof signal<boolean>>;
    speakGreeting: ReturnType<typeof vi.fn>;
  };

  const create = async (history: AssistantHistoryItem[] = [], welcome: StartGreetingAnswer | null = null, asksWelcome = true): Promise<void> => {
    const gate = new Promise<void>((resolve) => (release = resolve));
    open = vi.fn(async function* (): AsyncGenerator<AssistantStreamEvent> {
      yield { kind: 'start' };
      yield { kind: 'content', text: 'Answer' };
      await gate;
      yield { kind: 'done' };
    });
    speech = {
      refresh: vi.fn(),
      prepare: vi.fn(),
      stop: vi.fn(),
      speaking: signal(false),
      failureKey: signal<string | null>(null),
      enabled: signal(false),
      greetingSpoken: signal(false),
      speakGreeting: vi.fn(),
    };
    mic = {
      refresh: vi.fn(),
      toggle: vi.fn(),
      cancel: vi.fn(),
      clearMessage: vi.fn(),
      available: signal(false),
      phase: signal<TestPhase>('idle'),
      listening: signal(false),
      level: signal(0),
      messageKey: signal<string | null>(null),
      transcripts: new Subject<RecognisedSpeech>(),
    };
    TestBed.configureTestingModule({
      imports: [AssistantBarComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        { provide: DataAssistantStreamService, useValue: { open } },
        { provide: AssistantSpeechService, useValue: speech },
        { provide: AssistantMicrophoneService, useValue: mic },
        { provide: WAIT, useValue: new ManualWait().wait },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    turns = TestBed.inject(AssistantTurnService);
    TestBed.inject(Router).navigated = true;
    fixture = TestBed.createComponent(AssistantBarComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: HISTORY_URL }).flush(history);
    http.expectOne({ method: 'POST', url: GUIDE_AT_START_URL }).flush({ claimed: false, overview: null });
    if (asksWelcome) {
      const request = http.expectOne({ method: 'POST', url: WELCOME_URL });
      welcomeBody = request.request.body;
      if (welcome === null) request.flush(null, { status: 204, statusText: 'No Content' });
      else request.flush(welcome);
    }
    await settle(fixture);
  };
  const input = (): HTMLInputElement => host.querySelector('#assistant-input') as HTMLInputElement;
  const sendButton = (): HTMLButtonElement | null => host.querySelector('#assistant-send');
  const originalButton = (): HTMLButtonElement | null => host.querySelector('#assistant-insert-original');
  const stopButton = (): HTMLButtonElement | null => host.querySelector('#assistant-stop');
  const collapseButton = (): HTMLButtonElement => host.querySelector('#assistant-bar-collapse') as HTMLButtonElement;
  const roundButton = (): HTMLButtonElement | null => host.querySelector('#assistant-bar-expand');
  const toggle = (): HTMLButtonElement => host.querySelector('#assistant-overlay-toggle') as HTMLButtonElement;
  const press = async (key: string, target: Element = input(), init: KeyboardEventInit = {}): Promise<void> => {
    target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init }));
    await settle(fixture);
  };

  beforeEach(() => globalThis.localStorage.clear());

  afterEach(() => {
    release?.();
    http.verify();
    globalThis.localStorage.clear();
  });

  it('reads the thread once when it appears', async () => {
    await create([{ id: 'a', role: 'User', content: 'Earlier', createdUtc: '2026-12-02T08:00:00Z' }]);

    expect(turns.messages().map((line) => line.content)).toEqual(['Earlier']);
    expect(turns.overlayOpen()).toBe(false);
  });

  describe('start greeting', () => {
    const SHORT = startGreetingOf({ kind: 'Short' });
    const bubble = (): HTMLElement | null => host.querySelector('#assistant-greeting');

    it('asks once when the bar appears, with the interface language, and shows nothing when it is switched off (204)', async () => {
      await create();

      expect(welcomeBody).toEqual({ language: 'en' });
      expect(bubble()).toBeNull();
    });

    it('shows the bubble above the row, as a status, and keeps the buttons of the bar as they are', async () => {
      await create([], SHORT);

      expect(bubble()?.textContent).toContain('Welcome back.');
      expect(host.querySelector('[role="status"] #assistant-greeting')).not.toBeNull();
      expect(host.querySelector('#assistant-input')).not.toBeNull();
    });

    it('closes with the close icon and gives the focus back to the field', async () => {
      await create([], SHORT);

      (host.querySelector('#assistant-greeting-close') as HTMLButtonElement).click();
      await settle(fixture);

      expect(bubble()).toBeNull();
      expect(document.activeElement).toBe(input());
    });

    it('closes on Esc and keeps the overlay as it was', async () => {
      await create([], SHORT);

      await press('Escape');

      expect(bubble()).toBeNull();
    });

    it('closes when the owner types', async () => {
      await create([], SHORT);

      typeInto(input(), 'Q');
      await settle(fixture);

      expect(bubble()).toBeNull();
    });

    it('closes when a question is asked', async () => {
      await create([], SHORT);
      typeInto(input(), 'Question');
      await settle(fixture);

      await press('Enter');

      expect(bubble()).toBeNull();
    });

    it('closes when the overlay is opened and then shows the greeting as the first line of the overlay', async () => {
      await create([{ id: 'a', role: 'User', content: 'Earlier', createdUtc: '2026-12-02T08:00:00Z' }], SHORT);

      toggle().click();
      await settle(fixture);

      expect(bubble()).toBeNull();
      const lines = Array.from(host.querySelectorAll('#assistant-log .line'));
      expect(lines.map((line) => [textOf(line.querySelector('.line-role')), textOf(line.querySelector('.line-text'))])).toEqual([
        ['Assistant', 'Welcome back.'],
        ['You', 'Earlier'],
      ]);
      expect(host.querySelector('#assistant-greeting-line')).toBe(lines[0]);
    });

    it('does not put the greeting into the thread, so it is neither stored nor deleted with it', async () => {
      await create([], SHORT);

      expect(turns.messages()).toEqual([]);
    });

    it('forgets the greeting when the bar goes away, and does not ask again for the next sign-in of this page view', async () => {
      await create([], SHORT);
      const greeting = TestBed.inject(StartGreetingService);

      fixture.destroy();

      expect(greeting.text()).toBeNull();
      expect(greeting.bubbleOpen()).toBe(false);
    });
  });

  it('has a labelled field and icon commands with a label and no text', async () => {
    await create();

    expect(input().getAttribute('aria-label')).toBe('Question to the assistant');
    expect(input().placeholder).toBe('Ask about your notes, accounts or token budget');
    expect(input().maxLength).toBe(2000);
    const buttons = Array.from(host.querySelectorAll('button'));
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual([GRIP_LABEL, COLLAPSE_LABEL, 'Send question', 'Show conversation']);
    expect(buttons.map((button) => button.getAttribute('title'))).toEqual([GRIP_LABEL, COLLAPSE_LABEL, 'Send question', 'Show conversation']);
    expect(buttons.map((button) => textOf(button))).toEqual(['', '', '', '']);
    expect(buttons.every((button) => button.querySelector('svg') !== null)).toBe(true);
  });

  it('keeps the send icon off while the field is empty', async () => {
    await create();
    expect(sendButton()?.disabled).toBe(true);

    typeInto(input(), '   ');
    await settle(fixture);
    expect(sendButton()?.disabled).toBe(true);

    typeInto(input(), 'Open notes?');
    await settle(fixture);
    expect(sendButton()?.disabled).toBe(false);
  });

  it('sends the question on Enter, empties the field and opens the overlay with the thread', async () => {
    await create();
    typeInto(input(), 'What did Anna want?');
    await settle(fixture);

    await press('Enter');

    expect(open).toHaveBeenCalledWith('What did Anna want?', expect.any(AbortSignal), {
      confirmsPendingId: null,
      language: expect.any(String),
      setupHelp: false,
    });
    expect(input().value).toBe('');
    expect(turns.overlayOpen()).toBe(true);
    expect(host.querySelector('app-assistant-transcript')).not.toBeNull();
    expect(Array.from(host.querySelectorAll('.line-text')).map((element) => element.textContent)).toEqual(['What did Anna want?', 'Answer']);
  });

  it('sends with the send icon too', async () => {
    await create();
    typeInto(input(), 'Budget?');
    await settle(fixture);

    sendButton()?.click();
    await settle(fixture);

    expect(open).toHaveBeenCalledTimes(1);
  });

  it('does not send on Enter of an input method composition, nor an empty field', async () => {
    await create();
    typeInto(input(), 'text');
    await settle(fixture);

    await press('Enter', input(), { isComposing: true });
    expect(open).not.toHaveBeenCalled();

    typeInto(input(), '');
    await settle(fixture);
    await press('Enter');
    expect(open).not.toHaveBeenCalled();
  });

  it('swaps send for stop while a turn runs, and stop ends the turn', async () => {
    await create();
    typeInto(input(), 'Question');
    await settle(fixture);
    await press('Enter');

    expect(sendButton()).toBeNull();
    expect(stopButton()?.getAttribute('aria-label')).toBe('Stop answering');
    expect(textOf(stopButton())).toBe('');

    stopButton()?.click();
    await settle(fixture);

    expect(turns.running()).toBe(false);
    expect(stopButton()).toBeNull();
    expect(sendButton()).not.toBeNull();
  });

  it('shows and hides the overlay with the toggle icon and hides it with Esc', async () => {
    await create();

    toggle().click();
    await settle(fixture);
    expect(host.querySelector('app-assistant-transcript')).not.toBeNull();
    expect(toggle().getAttribute('aria-label')).toBe('Hide conversation');
    expect(toggle().getAttribute('aria-expanded')).toBe('true');

    await press('Escape');
    expect(host.querySelector('app-assistant-transcript')).toBeNull();
    expect(toggle().getAttribute('aria-label')).toBe('Show conversation');

    toggle().click();
    await settle(fixture);
    await press('Escape', host.querySelector('#assistant-close') as Element);
    expect(host.querySelector('app-assistant-transcript')).toBeNull();
  });

  it('reads the state of the voice once when it appears', async () => {
    await create();

    expect(speech.refresh).toHaveBeenCalledTimes(1);
  });

  it('prepares the speech in the click handler itself, before the question goes out', async () => {
    await create();
    typeInto(input(), 'Question');
    await settle(fixture);

    sendButton()?.click();

    expect(speech.prepare).toHaveBeenCalledTimes(1);
    await settle(fixture);
    expect(speech.prepare.mock.invocationCallOrder[0]).toBeLessThan(open.mock.invocationCallOrder[0]);
  });

  it('prepares the speech on Enter too, and not when nothing is sent', async () => {
    await create();
    await press('Enter');
    expect(speech.prepare).not.toHaveBeenCalled();

    typeInto(input(), 'Question');
    await settle(fixture);
    await press('Enter');
    expect(speech.prepare).toHaveBeenCalledTimes(1);
  });

  it('shows a stop icon with the label of the computer-generated voice only while the answer is spoken, and it ends the speech', async () => {
    await create();
    expect(host.querySelector('#assistant-speech-stop')).toBeNull();

    speech.speaking.set(true);
    await settle(fixture);
    const stopSpeaking = host.querySelector('#assistant-speech-stop') as HTMLButtonElement;

    expect(stopSpeaking.getAttribute('aria-label')).toBe('Computer-generated voice: stop reading aloud');
    expect(textOf(stopSpeaking)).toBe('');
    expect(stopSpeaking.querySelector('svg')).not.toBeNull();

    stopSpeaking.click();
    expect(speech.stop).toHaveBeenCalledTimes(1);
  });

  describe('microphone', () => {
    const micButton = (): HTMLButtonElement | null => host.querySelector('#assistant-microphone');

    it('reads the state of the recognition once when it appears and offers no microphone while it is not ready', async () => {
      await create();

      expect(mic.refresh).toHaveBeenCalledTimes(1);
      expect(micButton()).toBeNull();
    });

    it('offers an icon command with a translated label and no text once the recognition is ready, and a click toggles', async () => {
      await create();
      mic.available.set(true);
      await settle(fixture);

      expect(micButton()?.getAttribute('aria-label')).toBe('Speak your question (at most 30 seconds)');
      expect(textOf(micButton())).toBe('');
      expect(micButton()?.querySelector('svg')).not.toBeNull();

      micButton()?.click();
      expect(mic.toggle).toHaveBeenCalledTimes(1);
    });

    it('shows the listening of speech interruption as the active tone of the icon with its own label, no text and no meter', async () => {
      await create();
      mic.available.set(true);
      await settle(fixture);
      expect(micButton()?.classList.contains('tone-active')).toBe(false);

      mic.listening.set(true);
      await settle(fixture);

      expect(micButton()?.classList.contains('tone-active')).toBe(true);
      expect(micButton()?.getAttribute('aria-label')).toBe('Listening: speak to stop the voice');
      expect(textOf(micButton())).toBe('');
      expect(host.querySelector('#assistant-microphone-meter')).toBeNull();
    });

    it('shows the recording state with its own label, the attention tone and a level meter', async () => {
      await create();
      mic.available.set(true);
      mic.phase.set('recording');
      mic.level.set(4);
      await settle(fixture);

      expect(micButton()?.getAttribute('aria-label')).toBe('End the recording and recognise the speech (Esc cancels)');
      const meter = host.querySelector('#assistant-microphone-meter') as HTMLElement;
      expect(meter.getAttribute('role')).toBe('meter');
      expect(meter.getAttribute('aria-valuenow')).toBe('4');
      expect(meter.getAttribute('aria-label')).toBe('Input level');
      expect(meter.querySelectorAll('.meter-bar.lit')).toHaveLength(4);
      expect(meter.querySelectorAll('.meter-bar')).toHaveLength(10);
      expect(micButton()?.disabled).toBe(false);
    });

    it('is switched off while the permission is asked, while the audio is sent and while a question is answered', async () => {
      await create();
      mic.available.set(true);

      for (const phase of ['starting', 'sending'] as const) {
        mic.phase.set(phase);
        await settle(fixture);
        expect(micButton()?.disabled).toBe(true);
      }

      mic.phase.set('idle');
      turns.running.set(true);
      await settle(fixture);
      expect(micButton()?.disabled).toBe(true);
      turns.running.set(false);
    });

    it('stays clickable for a recording that an interruption started while the answer still runs, so a click ends it', async () => {
      await create();
      mic.available.set(true);
      turns.running.set(true);
      mic.phase.set('recording');
      await settle(fixture);

      expect(micButton()?.disabled).toBe(false);
      micButton()?.click();
      expect(mic.toggle).toHaveBeenCalledTimes(1);
      turns.running.set(false);
    });

    it('puts the recognised text into the field behind what was typed, cut to the limit, and moves the focus there', async () => {
      await create();
      typeInto(input(), 'Open notes?');
      await settle(fixture);

      mic.transcripts.next({ text: 'and the budget', beforeCleanup: null });
      await settle(fixture);
      expect(input().value).toBe('Open notes? and the budget');
      expect(document.activeElement).toBe(input());

      mic.transcripts.next({ text: 'x'.repeat(3000), beforeCleanup: null });
      await settle(fixture);
      expect(input().value).toHaveLength(2000);
      expect(open).not.toHaveBeenCalled();
      expect(originalButton()).toBeNull();
    });

    it('offers the text before the smoothing as an icon command and puts it into the field behind what was typed', async () => {
      await create();
      typeInto(input(), 'Note:');
      await settle(fixture);

      mic.transcripts.next({ text: 'Zeig mir die Notizen.', beforeCleanup: 'Ähm, zeig mir die Notizen.' });
      await settle(fixture);

      expect(input().value).toBe('Note: Zeig mir die Notizen.');
      const button = originalButton();
      expect(button?.getAttribute('aria-label')).toBe('Insert original (text before smoothing)');
      expect(button?.querySelector('fa-icon')).not.toBeNull();

      button?.click();
      await settle(fixture);

      expect(input().value).toBe('Note: Ähm, zeig mir die Notizen.');
      expect(originalButton()).toBeNull();
      expect(document.activeElement).toBe(input());
      expect(open).not.toHaveBeenCalled();
    });

    it('stops offering the original once the field was changed, and offers it again when the change is undone', async () => {
      await create();
      mic.transcripts.next({ text: 'Zeig mir die Notizen.', beforeCleanup: 'Ähm, zeig mir die Notizen.' });
      await settle(fixture);

      typeInto(input(), 'Zeig mir die Notizen. Danke');
      await settle(fixture);
      expect(originalButton()).toBeNull();

      typeInto(input(), 'Zeig mir die Notizen.');
      await settle(fixture);
      expect(originalButton()).not.toBeNull();
    });

    it('stops offering the original once the text was sent, and a later recording without smoothing offers nothing', async () => {
      await create();
      mic.transcripts.next({ text: 'Zeig mir die Notizen.', beforeCleanup: 'Ähm, zeig mir die Notizen.' });
      await settle(fixture);

      sendButton()?.click();
      await settle(fixture);
      expect(originalButton()).toBeNull();
      turns.running.set(false);

      mic.transcripts.next({ text: 'Zeig mir die Notizen.', beforeCleanup: null });
      await settle(fixture);
      expect(originalButton()).toBeNull();
    });

    it('shows the hint or failure text of the microphone and clears it when the owner types', async () => {
      await create();
      mic.messageKey.set('assistant.microphone.nothing-recognised');
      await settle(fixture);

      expect(textOf(host.querySelector('#assistant-microphone-hint'))).toBe('Nothing was recognised. Speak again or type the question.');

      typeInto(input(), 'a');
      expect(mic.clearMessage).toHaveBeenCalled();
    });

    it('lets Esc cancel a recording and only then hides the overlay', async () => {
      await create();
      turns.overlayOpen.set(true);
      mic.phase.set('recording');
      await settle(fixture);

      await press('Escape');
      expect(mic.cancel).toHaveBeenCalledTimes(1);
      expect(turns.overlayOpen()).toBe(true);

      mic.phase.set('idle');
      await press('Escape');
      expect(turns.overlayOpen()).toBe(false);
    });

    it('cancels the recording when it goes away', async () => {
      await create();

      fixture.destroy();

      expect(mic.cancel).toHaveBeenCalled();
    });
  });

  describe('collapse to the round icon', () => {
    it('shows the field and an angle-right command to fold it while the bar is open, with a label, a tooltip and aria-expanded', async () => {
      await create();

      expect(input()).not.toBeNull();
      expect(roundButton()).toBeNull();
      expect(collapseButton().getAttribute('aria-label')).toBe(COLLAPSE_LABEL);
      expect(collapseButton().getAttribute('title')).toBe(COLLAPSE_LABEL);
      expect(collapseButton().getAttribute('aria-expanded')).toBe('true');
      expect(collapseButton().getAttribute('aria-controls')).toBe('assistant-bar-row');
      expect(host.querySelector('#assistant-bar-row')).not.toBeNull();
      expect(collapseButton().disabled).toBe(false);
      expect(textOf(collapseButton())).toBe('');
      expect(collapseButton().querySelector('svg[data-icon="angle-right"]')).not.toBeNull();
      expect(collapseButton().querySelector('svg[data-icon="robot"]')).toBeNull();
    });

    it('folds to only the round robot button, stores that and keeps the typed text for the next unfolding', async () => {
      await create();
      typeInto(input(), 'Half a question');
      await settle(fixture);

      collapseButton().click();
      await settle(fixture);

      expect(host.querySelectorAll('button').length).toBe(1);
      expect(input()).toBeNull();
      expect(host.querySelector('#assistant-bar-grip')).toBeNull();
      expect(roundButton()?.getAttribute('aria-label')).toBe(EXPAND_LABEL);
      expect(roundButton()?.getAttribute('title')).toBe(EXPAND_LABEL);
      expect(roundButton()?.getAttribute('aria-expanded')).toBe('false');
      expect(roundButton()?.querySelector('svg[data-icon="robot"]')).not.toBeNull();
      expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBe('collapsed');

      roundButton()?.click();
      await settle(fixture);

      expect(input().value).toBe('Half a question');
    });

    it('puts the focus on the round button when it folds, so a keyboard user does not lose the place', async () => {
      await create();

      collapseButton().click();
      await settle(fixture);

      expect(document.activeElement).toBe(roundButton());
    });

    it('unfolds with a click on the round button and puts the focus into the field', async () => {
      await create();
      collapseButton().click();
      await settle(fixture);

      roundButton()?.click();
      await settle(fixture);

      expect(roundButton()).toBeNull();
      expect(document.activeElement).toBe(input());
      expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
    });

    it('closes the overlay and the greeting, ends a spoken reply and drops a listening microphone when it folds', async () => {
      await create([], startGreetingOf({ kind: 'Short' }));
      toggle().click();
      await settle(fixture);
      expect(turns.overlayOpen()).toBe(true);

      collapseButton().click();
      await settle(fixture);

      expect(turns.overlayOpen()).toBe(false);
      expect(host.querySelector('app-assistant-transcript')).toBeNull();
      expect(host.querySelector('#assistant-greeting')).toBeNull();
      expect(speech.stop).toHaveBeenCalled();
      expect(mic.cancel).toHaveBeenCalled();
    });

    it('unfolds by itself when another part of the page asks the assistant a question, so the answer is not hidden', async () => {
      await create();
      collapseButton().click();
      await settle(fixture);
      expect(roundButton()).not.toBeNull();

      void turns.send('Asked by a card on the page');
      await settle(fixture);

      expect(roundButton()).toBeNull();
      expect(input()).not.toBeNull();
      expect(host.querySelector('app-assistant-transcript')).not.toBeNull();
      expect(stopButton()).not.toBeNull();
      expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
    });

    it('starts folded when the browser has stored that, without asking for the greeting', async () => {
      globalThis.localStorage.setItem(COLLAPSED_KEY, 'collapsed');

      await create([], null, false);

      expect(input()).toBeNull();
      expect(roundButton()).not.toBeNull();
      expect(host.querySelectorAll('button').length).toBe(1);
    });

    it('starts the channel guide also while folded, so a navigate request of the assistant is never lost', async () => {
      globalThis.localStorage.setItem(COLLAPSED_KEY, 'collapsed');

      await create([], null, false);

      expect((turns as unknown as { navigationRequests: Subject<unknown> }).navigationRequests.observed).toBe(true);
    });

    it('starts open when nothing is stored, and ignores any other stored value', async () => {
      globalThis.localStorage.setItem(COLLAPSED_KEY, 'yes');

      await create();

      expect(input()).not.toBeNull();
      expect(roundButton()).toBeNull();
    });

    it('cannot fold while a recording runs, the permission is asked or the audio is sent, and says so with disabled and aria-disabled', async () => {
      await create();
      mic.available.set(true);

      for (const phase of ['starting', 'recording', 'sending'] as const) {
        mic.phase.set(phase);
        await settle(fixture);
        expect(collapseButton().disabled).toBe(true);
        expect(collapseButton().getAttribute('aria-disabled')).toBe('true');
        collapseButton().click();
        await settle(fixture);
        expect(roundButton()).toBeNull();
        expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
      }

      mic.phase.set('idle');
      await settle(fixture);
      expect(collapseButton().disabled).toBe(false);
      expect(collapseButton().getAttribute('aria-disabled')).toBe('false');
    });

    it('cannot fold while a question is answered, and can again afterwards', async () => {
      await create();
      typeInto(input(), 'Question');
      await settle(fixture);
      await press('Enter');

      expect(turns.running()).toBe(true);
      expect(collapseButton().disabled).toBe(true);
      expect(collapseButton().getAttribute('aria-disabled')).toBe('true');
      collapseButton().click();
      await settle(fixture);
      expect(input()).not.toBeNull();

      stopButton()?.click();
      await settle(fixture);

      expect(collapseButton().disabled).toBe(false);
    });

    it('refuses to fold in the handler itself even when the button is forced', async () => {
      await create();
      mic.phase.set('recording');
      await settle(fixture);
      collapseButton().disabled = false;

      collapseButton().click();
      await settle(fixture);

      expect(input()).not.toBeNull();
      expect(globalThis.localStorage.getItem(COLLAPSED_KEY)).toBeNull();
    });
  });

  it('ends the speech when it goes away', async () => {
    await create();

    fixture.destroy();

    expect(speech.stop).toHaveBeenCalled();
  });

  it('forgets the thread when it goes away', async () => {
    await create();
    turns.messages.set([{ key: '1', role: 'User', content: 'Secret question', createdUtc: '2026-12-09T08:30:00Z' }]);
    turns.overlayOpen.set(true);

    fixture.destroy();

    expect(turns.messages()).toEqual([]);
    expect(turns.overlayOpen()).toBe(false);
  });

  describe('position', () => {
    const grip = (): HTMLButtonElement => host.querySelector('#assistant-bar-grip') as HTMLButtonElement;
    const shift = (): { x: number; y: number } => {
      const match = TRANSLATION.exec(host.style.transform);
      return match === null ? { x: 0, y: 0 } : { x: Number(match[1]), y: Number(match[2]) };
    };
    const pointer = (type: string, target: Element, clientX: number, clientY: number, init: PointerEventInit = {}): void => {
      const pressed = type === 'pointerdown' || type === 'pointermove' ? 1 : 0;
      target.dispatchEvent(new PointerEvent(type, { pointerId: 1, pointerType: 'mouse', button: 0, buttons: pressed, bubbles: true, cancelable: true, clientX, clientY, ...init }));
    };
    const drag = (target: Element, from: [number, number], to: [number, number]): void => {
      pointer('pointerdown', target, from[0], from[1]);
      pointer('pointermove', target, to[0], to[1]);
      pointer('pointerup', target, to[0], to[1]);
    };
    const stored = (): string | null => globalThis.localStorage.getItem(OFFSET_KEY);
    const resize = (width: number, height: number): void => {
      Object.defineProperty(globalThis, 'innerWidth', { value: width, configurable: true, writable: true });
      Object.defineProperty(globalThis, 'innerHeight', { value: height, configurable: true, writable: true });
      globalThis.dispatchEvent(new Event('resize'));
    };

    let main: HTMLElement;
    let mainTop = HEADER_HEIGHT;

    beforeEach(() => {
      resize(VIEWPORT.width, VIEWPORT.height);
      mainTop = HEADER_HEIGHT;
      main = document.createElement('main');
      main.id = 'main-content';
      document.body.appendChild(main);
      vi.spyOn(HTMLElement.prototype, 'getBoundingClientRect').mockImplementation(function (this: HTMLElement) {
        const isRow = this.classList.contains('bar-row');
        const isBubble = this.classList.contains('bar-bubble');
        const applied = isRow || isBubble ? shift() : { x: 0, y: 0 };
        const row = isRow
          ? DEFAULT_ROW
          : isBubble
            ? DEFAULT_BUBBLE
            : this === main
            ? { left: RAIL_WIDTH, top: mainTop, right: globalThis.innerWidth, bottom: globalThis.innerHeight - FOOTER_HEIGHT }
            : { left: 0, top: 0, right: 0, bottom: 0 };
        return {
          ...row,
          left: row.left + applied.x,
          right: row.right + applied.x,
          top: row.top + applied.y,
          bottom: row.bottom + applied.y,
          width: row.right - row.left,
          height: row.bottom - row.top,
          x: row.left + applied.x,
          y: row.top + applied.y,
          toJSON: () => ({}),
        } as DOMRect;
      });
    });

    afterEach(() => {
      vi.restoreAllMocks();
      main.remove();
      resize(1024, 768);
    });

    const createWithGrip = async (): Promise<void> => {
      await create();
      grip().setPointerCapture = vi.fn();
    };

    it('has a focusable grip with a label and a tooltip that is a button, not a text', async () => {
      await createWithGrip();

      expect(grip().tagName).toBe('BUTTON');
      expect(grip().tabIndex).toBe(0);
      expect(grip().getAttribute('aria-label')).toBe(GRIP_LABEL);
      expect(grip().getAttribute('title')).toBe(GRIP_LABEL);
      expect(grip().getAttribute('aria-keyshortcuts')).toBe('ArrowLeft ArrowRight ArrowUp ArrowDown Home');
      expect(textOf(host.querySelector(`#${grip().getAttribute('aria-describedby')}`))).toBe('Drag, or use the arrow keys. Double-click or Home returns it to its place.');
      expect(textOf(grip())).toBe('');
      expect(grip().querySelector('svg')).not.toBeNull();
    });

    it('starts at the default place and stores nothing', async () => {
      await createWithGrip();

      expect(host.style.transform).toBe('');
      expect(stored()).toBeNull();
    });

    it('follows a drag of the grip, captures the pointer and stores the place when the pointer is released', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 400, 700);
      expect(grip().setPointerCapture).toHaveBeenCalledWith(1);
      pointer('pointermove', grip(), 450, 600);
      expect(shift()).toEqual({ x: 50, y: -100 });
      expect(stored()).toBeNull();
      pointer('pointerup', grip(), 450, 600);

      expect(stored()).toBe('50,-100');
    });

    it('works with a finger and a pen too', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0, { pointerType: 'touch', button: -1 });
      pointer('pointermove', grip(), 20, -30, { pointerType: 'touch', button: -1 });
      pointer('pointerup', grip(), 20, -30, { pointerType: 'touch', button: -1 });
      expect(shift()).toEqual({ x: 20, y: -30 });

      pointer('pointerdown', grip(), 0, 0, { pointerType: 'pen' });
      pointer('pointermove', grip(), 5, 5, { pointerType: 'pen' });
      pointer('pointerup', grip(), 5, 5, { pointerType: 'pen' });
      expect(shift()).toEqual({ x: 25, y: -25 });
    });

    it('never leaves the viewport while dragging', async () => {
      await createWithGrip();

      drag(grip(), [0, 0], [5000, 5000]);
      expect(shift()).toEqual({ x: 100, y: 16 });

      drag(grip(), [0, 0], [-9000, -9000]);
      expect(shift()).toEqual({ x: 0, y: -635 });
      expect(stored()).toBe('0,-635');
    });

    it('ignores another pointer and a secondary mouse button', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0, { button: 2 });
      pointer('pointermove', grip(), 50, 50);
      expect(shift()).toEqual({ x: 0, y: 0 });

      pointer('pointerdown', grip(), 0, 0);
      pointer('pointermove', grip(), 50, 50, { pointerId: 2 });
      pointer('pointerup', grip(), 50, 50, { pointerId: 2 });
      expect(shift()).toEqual({ x: 0, y: 0 });
      expect(stored()).toBeNull();
    });

    it('stays inside the main area: not over the rail, and not over a header with a navigation above the main area', async () => {
      mainTop = 200;
      await createWithGrip();

      drag(grip(), [0, 0], [-9000, -9000]);

      expect(shift()).toEqual({ x: 0, y: -500 });
    });

    it('tells the overlay how much room it has on its side', async () => {
      await createWithGrip();
      expect(host.style.getPropertyValue('--assistant-overlay-space')).toBe(`${DEFAULT_ROW.top - HEADER_HEIGHT}px`);

      drag(grip(), [0, 0], [0, -9000]);
      expect(host.style.getPropertyValue('--assistant-overlay-space')).toBe(`${VIEWPORT.height - FOOTER_HEIGHT - (DEFAULT_ROW.bottom - 635)}px`);
    });

    it('ends the drag and stores the place on pointercancel', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0);
      pointer('pointermove', grip(), 20, -20);
      pointer('pointercancel', grip(), 20, -20);
      expect(stored()).toBe('20,-20');
      pointer('pointermove', grip(), 60, -60);

      expect(shift()).toEqual({ x: 20, y: -20 });
    });

    it('ends the drag and stores the place when the pointer capture is lost', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0);
      pointer('pointermove', grip(), 20, -20);
      pointer('lostpointercapture', grip(), 20, -20);
      expect(stored()).toBe('20,-20');
      pointer('pointermove', grip(), 60, -60);

      expect(shift()).toEqual({ x: 20, y: -20 });
    });

    it('ends the drag when the mouse moves with no button pressed, as after a release outside the window', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 0, 0);
      pointer('pointermove', grip(), 20, -20);
      pointer('pointermove', grip(), 60, -60, { buttons: 0 });
      expect(stored()).toBe('20,-20');
      pointer('pointermove', grip(), 90, -90);

      expect(shift()).toEqual({ x: 20, y: -20 });
    });

    it('does not start a second drag while one runs', async () => {
      await createWithGrip();

      pointer('pointerdown', grip(), 100, 100);
      pointer('pointerdown', grip(), 500, 500, { pointerId: 2 });
      pointer('pointermove', grip(), 120, 90);
      expect(shift()).toEqual({ x: 20, y: -10 });
      pointer('pointermove', grip(), 520, 490, { pointerId: 2 });

      expect(shift()).toEqual({ x: 20, y: -10 });
    });

    it('does not drag when the pointer cannot be captured', async () => {
      await createWithGrip();
      grip().setPointerCapture = vi.fn(() => {
        throw new DOMException('gone', 'InvalidStateError');
      });

      expect(() => pointer('pointerdown', grip(), 0, 0)).not.toThrow();
      pointer('pointermove', grip(), 50, -50);

      expect(host.style.transform).toBe('');
    });

    it('moves nothing when the pointer is dragged on the text field, and the field keeps working', async () => {
      await createWithGrip();
      mic.available.set(true);
      await settle(fixture);

      drag(input(), [0, 0], [-80, -80]);
      drag(host.querySelector('#assistant-microphone') as Element, [0, 0], [-80, -80]);
      drag(host.querySelector('.bar-row') as Element, [0, 0], [-80, -80]);

      expect(host.style.transform).toBe('');
      expect(stored()).toBeNull();
      typeInto(input(), 'still typing');
      await settle(fixture);
      expect(input().value).toBe('still typing');
      expect(sendButton()?.disabled).toBe(false);
    });

    it('moves with the arrow keys in steps and stores each place', async () => {
      await createWithGrip();

      await press('ArrowUp', grip());
      expect(shift()).toEqual({ x: 0, y: -16 });
      await press('ArrowRight', grip());
      await press('ArrowRight', grip());
      expect(shift()).toEqual({ x: 32, y: -16 });
      await press('ArrowLeft', grip());
      await press('ArrowDown', grip());
      expect(shift()).toEqual({ x: 16, y: 0 });
      expect(stored()).toBe('16,0');
    });

    it('does not move past the edge with the arrow keys, and leaves keys with a modifier alone', async () => {
      await createWithGrip();

      for (let step = 0; step < 10; step++) await press('ArrowRight', grip());
      expect(shift().x).toBe(100);

      await press('ArrowLeft', grip(), { ctrlKey: true });
      await press('a', grip());
      expect(shift().x).toBe(100);
    });

    it('returns to the default place with Home and with a double click, and forgets the stored place', async () => {
      await createWithGrip();
      await press('ArrowUp', grip());
      expect(stored()).toBe('0,-16');

      await press('Home', grip());
      expect(host.style.transform).toBe('');
      expect(stored()).toBeNull();

      await press('ArrowUp', grip());
      expect(stored()).toBe('0,-16');
      pointer('pointerdown', grip(), 0, 0);
      pointer('pointerup', grip(), 0, 0);
      grip().dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      expect(host.style.transform).toBe('');
      expect(stored()).toBeNull();
    });

    it('does not take two quick drags for a double click, and still resets on a real double click afterwards', async () => {
      await createWithGrip();

      drag(grip(), [0, 0], [30, -30]);
      drag(grip(), [30, -30], [40, -40]);
      grip().dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      expect(shift()).toEqual({ x: 40, y: -40 });
      expect(stored()).toBe('40,-40');

      grip().dispatchEvent(new MouseEvent('dblclick', { bubbles: true }));
      expect(host.style.transform).toBe('');
    });

    it('is placed where it was left when it appears', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '30,-50');

      await createWithGrip();

      expect(shift()).toEqual({ x: 30, y: -50 });
    });

    it('is pulled back inside when the stored place is off screen, without losing the stored place', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '5000,-9000');

      await createWithGrip();

      expect(shift()).toEqual({ x: 100, y: -635 });
      expect(stored()).toBe('5000,-9000');
    });

    it('is clamped when the window gets smaller and returns to the chosen place when it gets larger again', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '0,0');
      await createWithGrip();
      drag(grip(), [0, 0], [0, 10]);
      expect(shift().y).toBe(10);

      resize(1000, 700);
      expect(shift().y).toBe(-84);
      expect(stored()).toBe('0,10');

      resize(1000, 800);
      expect(shift().y).toBe(10);
    });

    it('keeps the folded icon at the bottom end whatever place the full bar was moved to, and returns to that place when unfolded', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '50,-200');
      await createWithGrip();
      expect(shift()).toEqual({ x: 50, y: -200 });

      collapseButton().click();
      await settle(fixture);

      expect(roundButton()).not.toBeNull();
      expect(host.style.transform).toBe('');
      expect(stored()).toBe('50,-200');

      roundButton()?.click();
      await settle(fixture);

      expect(shift()).toEqual({ x: 50, y: -200 });
    });

    it('returns to the chosen place also when another part of the page unfolds it (the channel guide)', async () => {
      globalThis.localStorage.setItem(OFFSET_KEY, '50,-200');
      await createWithGrip();
      collapseButton().click();
      await settle(fixture);
      expect(host.style.transform).toBe('');

      TestBed.inject(AssistantBarCollapseService).expand();
      await settle(fixture);

      expect(shift()).toEqual({ x: 50, y: -200 });
    });

    it('keeps the folded icon inside the main area when the window gets smaller', async () => {
      globalThis.localStorage.setItem(COLLAPSED_KEY, 'collapsed');
      await create([], null, false);
      expect(host.style.transform).toBe('');

      resize(800, 700);
      await settle(fixture);

      expect(shift()).toEqual({ x: -90, y: -76 });
      expect(stored()).toBeNull();

      resize(VIEWPORT.width, VIEWPORT.height);
      expect(host.style.transform).toBe('');
    });

    it('opens the overlay above the row at the bottom and below it near the top', async () => {
      await createWithGrip();
      toggle().click();
      await settle(fixture);
      expect(host.querySelector('app-assistant-transcript')?.classList.contains('bar-transcript-below')).toBe(false);

      drag(grip(), [0, 0], [0, -9000]);
      await settle(fixture);
      expect(host.querySelector('app-assistant-transcript')?.classList.contains('bar-transcript-below')).toBe(true);

      await press('Home', grip());
      await settle(fixture);
      expect(host.querySelector('app-assistant-transcript')?.classList.contains('bar-transcript-below')).toBe(false);
    });
  });
});
