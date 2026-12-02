// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The input bar of the assistant, fixed at the bottom of the main area above the footer: a text field (Enter sends, Esc hides the
 * overlay) and the icon commands send (a paper plane; while a turn runs it is replaced by stop, a square) and show or hide the
 * transcript overlay, and, while an answer is read aloud, an icon that stops the voice. The overlay itself is the transcript component, shown above the bar. The thread is read once when the bar
 * appears and forgotten when it goes away (sign-out), so a thread never stays in the memory of the page for the next owner.
 * @param text - What the owner has typed so far
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, OnInit, signal, viewChild } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { ASSISTANT_MESSAGE_MAX_CHARS } from '../../../domain/constants/assistant.constants';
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
  private readonly field = viewChild<ElementRef<HTMLInputElement>>('field');

  protected readonly icons = ASSISTANT_BAR_ICONS;
  protected readonly maxChars = ASSISTANT_MESSAGE_MAX_CHARS;
  protected readonly text = signal('');
  protected readonly canSend = computed(() => !this.turns.running() && this.text().trim() !== '');

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.turns.reset();
      this.speech.stop();
    });
  }

  ngOnInit(): void {
    this.turns.loadHistory();
    this.speech.refresh();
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
