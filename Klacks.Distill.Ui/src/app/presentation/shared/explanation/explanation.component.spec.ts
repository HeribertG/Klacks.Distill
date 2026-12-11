// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { PreferenceStorageService } from '../../../infrastructure/storage/preference-storage.service';
import { VoiceStatus } from '../../../domain/models/speech/voice-status.interface';
import { ExplainTopic } from '../../../domain/models/assistant/explain-topic.type';
import { ExplanationComponent } from './explanation.component';

const TEXT = 'Distill schickt Mailtexte an den KI-Anbieter. Notizen ohne KI entstehen weiter.';

describe('ExplanationComponent', () => {
  let fixture: ComponentFixture<ExplanationComponent>;
  let status: ReturnType<typeof signal<VoiceStatus | null>>;
  let spoken: ReturnType<typeof signal<string | null>>;
  let speech: { status: typeof status; explanationSpoken: typeof spoken; readExplanation: ReturnType<typeof vi.fn>; stop: ReturnType<typeof vi.fn> };

  const setup = (stored: string | null, explainTopic: ExplainTopic | null = null): void => {
    status = signal<VoiceStatus | null>({ ready: true, reason: null, spokenReplies: false, replyVoice: 'supertonic:F1', models: 'Ready' });
    spoken = signal<string | null>(null);
    speech = { status, explanationSpoken: spoken, readExplanation: vi.fn(), stop: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ExplanationComponent, TranslateModule.forRoot()],
      providers: [
        { provide: AssistantSpeechService, useValue: speech },
        { provide: PreferenceStorageService, useValue: { read: () => stored, write: vi.fn() } },
      ],
    });
    fixture = TestBed.createComponent(ExplanationComponent);
    fixture.componentRef.setInput('explanationId', 'ai-intro');
    fixture.componentRef.setInput('title', 'Was an den KI-Anbieter geht');
    fixture.componentRef.setInput('text', TEXT);
    fixture.componentRef.setInput('explainTopic', explainTopic);
    fixture.detectChanges();
  };
  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const toggle = (): HTMLButtonElement => element().querySelector('.explanation-toggle') as HTMLButtonElement;
  const body = (): HTMLElement => element().querySelector('#ai-intro') as HTMLElement;
  const speaker = (): HTMLButtonElement => element().querySelector('.explanation-speak') as HTMLButtonElement;

  afterEach(() => TestBed.resetTestingModule());

  it('starts closed: the title is shown, the text is in the page but hidden', () => {
    setup(null);

    expect(toggle().textContent?.trim()).toBe('Was an den KI-Anbieter geht');
    expect(toggle().getAttribute('aria-expanded')).toBe('false');
    expect(toggle().getAttribute('aria-controls')).toBe('ai-intro');
    expect(body().hidden).toBe(true);
    expect(body().textContent).toBe(TEXT);
  });

  it('opens and closes on a click on the title', () => {
    setup(null);

    toggle().click();
    fixture.detectChanges();
    expect(body().hidden).toBe(false);
    expect(toggle().getAttribute('aria-expanded')).toBe('true');

    toggle().click();
    fixture.detectChanges();
    expect(body().hidden).toBe(true);
  });

  it('starts open when the owner opened it before', () => {
    setup('ai-intro');

    expect(body().hidden).toBe(false);
  });

  it('reads the whole text aloud while closed, without opening it', () => {
    setup(null);

    speaker().click();
    fixture.detectChanges();

    expect(speech.readExplanation).toHaveBeenCalledWith('ai-intro', TEXT);
    expect(body().hidden).toBe(true);
  });

  it('shows a stop icon while this explanation is read and stops on a click, on the same button', () => {
    setup(null);
    const before = speaker();
    spoken.set('ai-intro');
    fixture.detectChanges();

    expect(speaker()).toBe(before);

    expect(speaker().getAttribute('aria-label')).toBe('common.explanation.stop');
    speaker().click();
    expect(speech.stop).toHaveBeenCalled();
  });

  it('keeps the speaker when another explanation is read', () => {
    setup(null);
    spoken.set('budget-hint');
    fixture.detectChanges();

    expect(speaker().getAttribute('aria-label')).toBe('common.explanation.read');
  });

  it('marks the speaker disabled with the reason while the voice is not ready', () => {
    setup(null);
    status.set({ ready: false, reason: 'VoiceNotInstalled', spokenReplies: false, replyVoice: 'supertonic:F1', models: 'Ready' });
    fixture.detectChanges();

    expect(speaker().getAttribute('aria-disabled')).toBe('true');
    expect(speaker().getAttribute('aria-label')).toBe('common.explanation.voice-not-ready');
    speaker().click();
    expect(speech.readExplanation).not.toHaveBeenCalled();
    expect(speech.stop).not.toHaveBeenCalled();
  });

  it('shows no explain icon when its topic is null on purpose', () => {
    setup(null);

    expect(element().querySelector('app-explain-button')).toBeNull();
  });

  it('shows the explain icon of its topic next to the speaker', () => {
    setup(null, 'vault');

    const icon = element().querySelector('.explanation-head app-explain-button button') as HTMLButtonElement;
    expect(icon.getAttribute('data-topic')).toBe('vault');
    expect(icon.getAttribute('aria-describedby')).toBe('ai-intro');
  });
});
