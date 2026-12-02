// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { Subject } from 'rxjs';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AssistantMicrophoneService } from '../../../application/assistant/assistant-microphone.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { TestPhase } from '../../../domain/models/speech/test-phase.type';
import { AssistantHistoryItem } from '../../../domain/models/assistant/assistant-history-item.interface';
import { AssistantStreamEvent } from '../../../domain/models/assistant/assistant-stream-event.type';
import { DataAssistantStreamService } from '../../../infrastructure/api/data-assistant-stream.service';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantBarComponent } from './assistant-bar.component';

const HISTORY_URL = '/api/assistant/history';

describe('AssistantBarComponent', () => {
  let fixture: ComponentFixture<AssistantBarComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let turns: AssistantTurnService;
  let release: () => void;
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
    transcripts: Subject<string>;
  };
  let speech: {
    refresh: ReturnType<typeof vi.fn>;
    prepare: ReturnType<typeof vi.fn>;
    stop: ReturnType<typeof vi.fn>;
    speaking: ReturnType<typeof signal<boolean>>;
    failureKey: ReturnType<typeof signal<string | null>>;
  };

  const create = async (history: AssistantHistoryItem[] = []): Promise<void> => {
    const gate = new Promise<void>((resolve) => (release = resolve));
    open = vi.fn(async function* (): AsyncGenerator<AssistantStreamEvent> {
      yield { kind: 'start' };
      yield { kind: 'content', text: 'Answer' };
      await gate;
      yield { kind: 'done' };
    });
    speech = { refresh: vi.fn(), prepare: vi.fn(), stop: vi.fn(), speaking: signal(false), failureKey: signal<string | null>(null) };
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
      transcripts: new Subject<string>(),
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
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    turns = TestBed.inject(AssistantTurnService);
    fixture = TestBed.createComponent(AssistantBarComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: HISTORY_URL }).flush(history);
    await settle(fixture);
  };
  const input = (): HTMLInputElement => host.querySelector('#assistant-input') as HTMLInputElement;
  const sendButton = (): HTMLButtonElement | null => host.querySelector('#assistant-send');
  const stopButton = (): HTMLButtonElement | null => host.querySelector('#assistant-stop');
  const toggle = (): HTMLButtonElement => host.querySelector('#assistant-overlay-toggle') as HTMLButtonElement;
  const press = async (key: string, target: Element = input(), init: KeyboardEventInit = {}): Promise<void> => {
    target.dispatchEvent(new KeyboardEvent('keydown', { key, bubbles: true, cancelable: true, ...init }));
    await settle(fixture);
  };

  afterEach(() => {
    release?.();
    http.verify();
  });

  it('reads the thread once when it appears', async () => {
    await create([{ id: 'a', role: 'User', content: 'Earlier', createdUtc: '2026-12-02T08:00:00Z' }]);

    expect(turns.messages().map((line) => line.content)).toEqual(['Earlier']);
    expect(turns.overlayOpen()).toBe(false);
  });

  it('has a labelled field and icon commands with a label and no text', async () => {
    await create();

    expect(input().getAttribute('aria-label')).toBe('Question to the assistant');
    expect(input().placeholder).toBe('Ask about your notes, accounts or token budget');
    expect(input().maxLength).toBe(2000);
    const buttons = Array.from(host.querySelectorAll('button'));
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual(['Send question', 'Show conversation']);
    expect(buttons.map((button) => button.getAttribute('title'))).toEqual(['Send question', 'Show conversation']);
    expect(buttons.map((button) => textOf(button))).toEqual(['', '']);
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

    expect(open).toHaveBeenCalledWith('What did Anna want?', expect.any(AbortSignal));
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

      mic.transcripts.next('and the budget');
      await settle(fixture);
      expect(input().value).toBe('Open notes? and the budget');
      expect(document.activeElement).toBe(input());

      mic.transcripts.next('x'.repeat(3000));
      await settle(fixture);
      expect(input().value).toHaveLength(2000);
      expect(open).not.toHaveBeenCalled();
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

  it('ends the speech when it goes away', async () => {
    await create();

    fixture.destroy();

    expect(speech.stop).toHaveBeenCalled();
  });

  it('forgets the thread when it goes away', async () => {
    await create();
    turns.messages.set([{ key: '1', role: 'User', content: 'Secret question' }]);
    turns.overlayOpen.set(true);

    fixture.destroy();

    expect(turns.messages()).toEqual([]);
    expect(turns.overlayOpen()).toBe(false);
  });
});
