// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The round speaker icon below an answer bubble of the assistant: it reads that answer aloud, and while it is read it becomes a
 * crossed speaker that ends the speech. It is not shown at all while the voice is not ready or the switch for spoken replies is
 * off (the same condition as the start greeting), except while its own line is read. It is one button whose icon and label follow
 * the state, so it keeps the keyboard focus. The click handler itself starts the voice, as the audio of the browser needs a
 * click; one line is read at a time, starting another ends the first.
 * @param messageKey - The key of the line of the thread this icon belongs to
 * @param text - The text of the line as the owner sees it (plain text)
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ASSISTANT_TRANSCRIPT_ICONS } from './assistant-transcript-icons.constants';

@Component({
  selector: 'app-assistant-message-speak',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './assistant-message-speak.component.html',
  styleUrl: './assistant-message-speak.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantMessageSpeakComponent {
  readonly messageKey = input.required<string>();
  readonly text = input.required<string>();

  protected readonly speech = inject(AssistantSpeechService);
  protected readonly icons = ASSISTANT_TRANSCRIPT_ICONS;
  protected readonly reading = computed(() => this.speech.messageSpoken() === this.messageKey());

  protected toggle(): void {
    if (this.reading()) this.speech.stop();
    else this.speech.readMessage(this.messageKey(), this.text());
  }
}
