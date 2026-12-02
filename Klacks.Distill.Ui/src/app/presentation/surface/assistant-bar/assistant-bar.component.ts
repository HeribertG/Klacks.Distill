// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The input bar of the assistant, fixed at the bottom of the main area above the footer: a text field (Enter sends, Esc hides the
 * overlay) and the icon commands send (a paper plane; while a turn runs it is replaced by stop, a square) and show or hide the
 * transcript overlay, and, while an answer is read aloud, an icon that stops the voice. When the speech recognition is ready a
 * microphone icon records the question (a second click ends the recording, Esc cancels it) and puts the recognised text into the
 * field, where the owner sends it. While the microphone listens over a spoken reply (speech interruption), the icon is in its
 * active tone and its label says so. The overlay itself is the transcript component, shown above the bar. The thread is read once when the bar
 * appears and forgotten when it goes away (sign-out), so a thread never stays in the memory of the page for the next owner.
 * @param text - What the owner has typed so far
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, OnInit, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantMicrophoneService } from '../../../application/assistant/assistant-microphone.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { AssistantSpeech } from '../../../domain/constants/assistant-speech.constants';
import { ASSISTANT_MESSAGE_MAX_CHARS } from '../../../domain/constants/assistant.constants';
import { SpeechLimits } from '../../../domain/constants/speech.constants';
import { appendTranscript } from '../../../domain/helpers/transcript-append.helper';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { AssistantTranscriptComponent } from '../assistant-transcript/assistant-transcript.component';
import { ASSISTANT_BAR_ICONS } from './assistant-bar-icons.constants';

@Component({
  selector: 'app-assistant-bar',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, AssistantTranscriptComponent],
  templateUrl: './assistant-bar.component.html',
  styleUrl: './assistant-bar.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantBarComponent implements OnInit {
  protected readonly turns = inject(AssistantTurnService);
  protected readonly speech = inject(AssistantSpeechService);
  protected readonly mic = inject(AssistantMicrophoneService);
  private readonly field = viewChild<ElementRef<HTMLInputElement>>('field');

  protected readonly icons = ASSISTANT_BAR_ICONS;
  protected readonly maxChars = ASSISTANT_MESSAGE_MAX_CHARS;
  protected readonly meterBars = Array.from({ length: SpeechLimits.LEVEL_BAR_COUNT }, (_, index) => index);
  protected readonly recordingSeconds = AssistantSpeech.RECORDING_SECONDS;
  protected readonly meterMax = SpeechLimits.LEVEL_BAR_COUNT;
  protected readonly text = signal('');
  protected readonly canSend = computed(() => !this.turns.running() && this.text().trim() !== '');

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.turns.reset();
      this.speech.stop();
      this.mic.cancel();
    });
    this.mic.transcripts.pipe(takeUntilDestroyed()).subscribe((spoken) => {
      this.text.update((current) => appendTranscript(current, spoken, this.maxChars));
      this.field()?.nativeElement.focus();
    });
  }

  ngOnInit(): void {
    this.turns.loadHistory();
    this.speech.refresh();
    this.mic.refresh();
  }

  protected onInput(value: string): void {
    this.text.set(value);
    this.mic.clearMessage();
  }

  protected onEscape(): void {
    if (this.mic.phase() === 'idle') {
      this.turns.closeOverlay();
    } else {
      this.mic.cancel();
    }
  }

  protected micLabelKey(): string {
    switch (this.mic.phase()) {
      case 'starting':
        return 'assistant.microphone.starting';
      case 'recording':
        return 'assistant.microphone.stop';
      case 'sending':
        return 'assistant.microphone.sending';
      default:
        return this.mic.listening() ? 'assistant.microphone.listening' : 'assistant.microphone.start';
    }
  }

  protected onEnter(event: Event): void {
    if ((event as KeyboardEvent).isComposing) return;
    event.preventDefault();
    this.send();
  }

  protected send(): void {
    if (!this.canSend()) return;
    const question = this.text();
    this.text.set('');
    this.speech.prepare();
    void this.turns.send(question);
    this.field()?.nativeElement.focus();
  }

  protected stopSpeaking(): void {
    this.speech.stop();
    this.field()?.nativeElement.focus();
  }

  protected stop(): void {
    this.turns.stop();
    this.field()?.nativeElement.focus();
  }
}
