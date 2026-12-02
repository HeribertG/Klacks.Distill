// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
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
    TestBed.configureTestingModule({
      imports: [AssistantBarComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        { provide: DataAssistantStreamService, useValue: { open } },
        { provide: AssistantSpeechService, useValue: speech },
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
