// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { StartGreetingAnswer } from '../../../domain/models/assistant/start-greeting-answer.interface';
import { DataStartGreetingService } from '../../../infrastructure/api/data-start-greeting.service';
import { settle, textOf } from '../../../testing/dom.testing';
import { startGreetingOf } from '../../../testing/start-greeting.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantGreetingBubbleComponent } from './assistant-greeting-bubble.component';

const HERE = dirname(fileURLToPath(import.meta.url));
const MARKUP = '<b>bold</b> <a href="https://example.com/x">link</a> <img src="x" onerror="alert(1)"> <script>alert(2)</script>';

describe('AssistantGreetingBubbleComponent', () => {
  let fixture: ComponentFixture<AssistantGreetingBubbleComponent>;
  let host: HTMLElement;
  let greeting: StartGreetingService;
  let enabled: WritableSignal<boolean>;
  let speaking: WritableSignal<boolean>;
  let failureKey: WritableSignal<string | null>;
  let speakGreeting: ReturnType<typeof vi.fn>;
  let stop: ReturnType<typeof vi.fn>;
  let closed: number;

  const show = async (answer: StartGreetingAnswer): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AssistantGreetingBubbleComponent],
      providers: [
        englishTranslation(),
        { provide: DataStartGreetingService, useValue: { welcome: () => of(answer) } },
        { provide: AssistantTurnService, useValue: { overlayOpen: signal(false) } },
        { provide: AssistantSpeechService, useValue: { enabled, greetingSpoken: speaking, failureKey, speakGreeting, stop } },
      ],
    });
    useEnglish();
    greeting = TestBed.inject(StartGreetingService);
    greeting.start();
    fixture = TestBed.createComponent(AssistantGreetingBubbleComponent);
    fixture.componentInstance.closed.subscribe(() => closed++);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const bubble = (): HTMLElement | null => host.querySelector('#assistant-greeting');
  const playButton = (): HTMLButtonElement | null => host.querySelector('button.greeting-speak');
  const closeButton = (): HTMLButtonElement | null => host.querySelector('#assistant-greeting-close');

  beforeEach(() => {
    globalThis.localStorage.clear();
    enabled = signal(true);
    speaking = signal(false);
    failureKey = signal<string | null>(null);
    speakGreeting = vi.fn();
    stop = vi.fn();
    closed = 0;
  });

  afterEach(() => {
    globalThis.localStorage.clear();
    TestBed.resetTestingModule();
  });

  it('is a status region that is there before the greeting, so a screen reader says the greeting when it appears', async () => {
    await show(startGreetingOf({ kind: 'Short' }));

    expect(host.querySelector('[role="status"]')).not.toBeNull();
    expect(host.querySelector('[role="status"] #assistant-greeting-text')).not.toBeNull();
  });

  it('shows the sentence of the greeting', async () => {
    await show(startGreetingOf({ kind: 'Short' }));

    expect(textOf(host.querySelector('#assistant-greeting-text'))).toBe('Welcome back.');
  });

  it('shows markup in a text of the model as literal text: no element, no link, no handler, no script', async () => {
    await show(startGreetingOf({ source: 'Model', text: MARKUP }));

    const text = host.querySelector('#assistant-greeting-text') as HTMLElement;
    expect(text.textContent).toBe(MARKUP);
    expect(text.children).toHaveLength(0);
    expect(host.querySelector('a, b, img, script, [onerror]')).toBeNull();
    expect(text.innerHTML).toContain('&lt;b&gt;bold&lt;/b&gt;');
  });

  it('has no innerHTML binding and no link in its template', () => {
    const template = readFileSync(join(HERE, 'assistant-greeting-bubble.component.html'), 'utf8');

    expect(template).not.toMatch(/innerHTML|\[outerHTML\]|bypassSecurityTrust|<a[\s>]/);
  });

  it('has icon commands with a label and no text: read aloud and close', async () => {
    await show(startGreetingOf({ kind: 'Short' }));

    const buttons = Array.from(host.querySelectorAll('button'));
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual(['Read the greeting aloud', 'Close the greeting']);
    expect(buttons.map((button) => button.getAttribute('title'))).toEqual(['Read the greeting aloud', 'Close the greeting']);
    expect(buttons.map((button) => textOf(button))).toEqual(['', '']);
    expect(buttons.every((button) => button.querySelector('svg') !== null)).toBe(true);
  });

  it('reads the greeting aloud only on a click, never by itself', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    expect(speakGreeting).not.toHaveBeenCalled();

    playButton()?.click();

    expect(speakGreeting).toHaveBeenCalledExactlyOnceWith('Welcome back.');
  });

  it('offers no read-aloud icon while the voice is not ready or the switch for spoken replies is off', async () => {
    enabled.set(false);
    await show(startGreetingOf({ kind: 'Short' }));

    expect(playButton()).toBeNull();
    expect(closeButton()).not.toBeNull();
  });

  it('turns the read-aloud icon into a stop icon while the greeting is read, and it ends the voice', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    speaking.set(true);
    await settle(fixture);

    expect(playButton()?.getAttribute('aria-label')).toBe('Stop reading aloud');
    playButton()?.click();

    expect(stop).toHaveBeenCalledOnce();
  });

  it('closes with the close icon, ends a voice that reads it, and tells the bar', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    speaking.set(true);

    closeButton()?.click();
    await settle(fixture);

    expect(bubble()).toBeNull();
    expect(stop).toHaveBeenCalledOnce();
    expect(closed).toBe(1);
    expect(greeting.bubbleOpen()).toBe(false);
  });

  it('shows nothing when there is no greeting or it was closed elsewhere', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    greeting.dismiss();
    await settle(fixture);

    expect(bubble()).toBeNull();
    expect(host.querySelector('button')).toBeNull();
  });

  it('shows the failure text of a spoken reply under the greeting', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    failureKey.set('speech.voice-error.voice-not-installed');
    await settle(fixture);

    expect(host.querySelector('#assistant-greeting-error')).not.toBeNull();
    expect(textOf(host.querySelector('#assistant-greeting-error'))).not.toContain('speech.voice-error');
  });
});
