// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The small bubble of the start greeting at the assistant bar: the sentence (plain text, put into the page by interpolation only,
 * so markup or a link in a text of the model is shown as it is and never works), the icon that reads it aloud, a text of a failed
 * spoken reply, and the icon that closes it. The bubble is a status region, so a screen reader says it once when it appears. It has no
 * timer: it stays until it is closed, Esc is pressed, the owner types or asks, or the overlay is opened (the overlay then shows
 * the greeting as its first line). Closing it also ends a voice that reads it.
 * @param closed - Emits when the owner closed the bubble with its icon, so the bar can take the focus back
 */
import { ChangeDetectionStrategy, Component, inject, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ASSISTANT_GREETING_ICONS } from './assistant-greeting-icons.constants';
import { AssistantGreetingSpeakComponent } from './assistant-greeting-speak.component';

@Component({
  selector: 'app-assistant-greeting-bubble',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, AssistantGreetingSpeakComponent],
  templateUrl: './assistant-greeting-bubble.component.html',
  styleUrl: './assistant-greeting-bubble.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantGreetingBubbleComponent {
  protected readonly greeting = inject(StartGreetingService);
  protected readonly speech = inject(AssistantSpeechService);
  protected readonly icons = ASSISTANT_GREETING_ICONS;

  readonly closed = output<void>();

  protected close(): void {
    if (this.greeting.speaking()) this.greeting.stopSpeaking();
    this.greeting.dismiss();
    this.closed.emit();
  }
}
