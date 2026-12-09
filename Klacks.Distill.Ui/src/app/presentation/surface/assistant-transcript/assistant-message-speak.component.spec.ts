// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { settle } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantMessageSpeakComponent } from './assistant-message-speak.component';

const KEY = 'local-3';
const TEXT = 'You have three new notes.';

describe('AssistantMessageSpeakComponent', () => {
  let fixture: ComponentFixture<AssistantMessageSpeakComponent>;
  let host: HTMLElement;
  let enabled: WritableSignal<boolean>;
  let messageSpoken: WritableSignal<string | null>;
  let readMessage: ReturnType<typeof vi.fn>;
  let stop: ReturnType<typeof vi.fn>;

  const show = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AssistantMessageSpeakComponent],
      providers: [englishTranslation(), { provide: AssistantSpeechService, useValue: { enabled, messageSpoken, readMessage, stop } }],
    });
    useEnglish();
    fixture = TestBed.createComponent(AssistantMessageSpeakComponent);
    fixture.componentRef.setInput('messageKey', KEY);
    fixture.componentRef.setInput('text', TEXT);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const button = (): HTMLButtonElement | null => host.querySelector('button');

  beforeEach(() => {
    enabled = signal(true);
    messageSpoken = signal<string | null>(null);
    readMessage = vi.fn();
    stop = vi.fn();
  });

  afterEach(() => TestBed.resetTestingModule());

  it('shows the play icon with a tooltip and an accessible name, and no text', async () => {
    await show();

    expect(button()?.getAttribute('aria-label')).toBe('Read this answer aloud');
    expect(button()?.getAttribute('title')).toBe('Read this answer aloud');
    expect(button()?.textContent?.trim()).toBe('');
    expect(button()?.classList.contains('tone-attention')).toBe(false);
  });

  it('reads the text of its own line on a click', async () => {
    await show();

    button()?.click();

    expect(readMessage).toHaveBeenCalledExactlyOnceWith(KEY, TEXT);
    expect(stop).not.toHaveBeenCalled();
  });

  it('is a real button, so the keyboard reaches it', async () => {
    await show();

    expect(button()?.tagName).toBe('BUTTON');
    expect(button()?.getAttribute('type')).toBe('button');
    expect(button()?.hasAttribute('tabindex')).toBe(false);
  });

  it('turns into the stop icon while its own line is read, and a click ends the speech', async () => {
    await show();
    messageSpoken.set(KEY);
    await settle(fixture);

    expect(button()?.getAttribute('aria-label')).toBe('Stop reading aloud');
    expect(button()?.classList.contains('tone-attention')).toBe(true);

    button()?.click();

    expect(stop).toHaveBeenCalledTimes(1);
    expect(readMessage).not.toHaveBeenCalled();
  });

  it('stays a play icon while another line is read', async () => {
    await show();
    messageSpoken.set('local-9');
    await settle(fixture);

    expect(button()?.getAttribute('aria-label')).toBe('Read this answer aloud');
  });

  it('is not shown at all while the voice is not ready or the switch for spoken replies is off', async () => {
    enabled.set(false);
    await show();

    expect(button()).toBeNull();

    enabled.set(true);
    await settle(fixture);
    expect(button()).not.toBeNull();
  });
});
