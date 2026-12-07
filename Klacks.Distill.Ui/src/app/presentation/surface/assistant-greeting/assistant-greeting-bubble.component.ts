// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The small bubble of the start greeting at the assistant bar: the sentence (plain text, put into the page by interpolation only,
 * so markup or a link in a text of the model is shown as it is and never works), the icon that reads it aloud, a text of a failed
 * spoken reply, and the icon that closes it. The bubble is a status region, so a screen reader says it once when it appears. It has no
 * timer: it stays until it is closed, Esc is pressed, the owner types or asks, or the overlay is opened (the overlay then shows
 * the greeting as its first line). Closing it also ends a voice that reads it. A welcome that names a first step also asks whether
 * it should lead the owner there, with two word buttons (an answer to a question, for which no icon really fits): "yes" closes the
 * bubble and opens the settings page at that step, "later" removes only the question and puts the focus on the close icon.
 * @param closed - Emits when the owner closed the bubble with its icon, so the bar can take the focus back
 */
import { afterNextRender, ChangeDetectionStrategy, Component, ElementRef, inject, Injector, output, signal, viewChild } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { FirstStepGuideService } from '../../../application/assistant/first-step-guide.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { GuidedFirstStep } from '../../../domain/models/assistant/guided-first-step.type';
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
  protected readonly guideDeclined = signal(false);
  private readonly guide = inject(FirstStepGuideService);
  private readonly injector = inject(Injector);
  private readonly closeButton = viewChild<ElementRef<HTMLButtonElement>>('closeButton');

  readonly closed = output<void>();

  protected close(): void {
    this.hide();
    this.closed.emit();
  }

  protected lead(step: GuidedFirstStep): void {
    this.hide();
    this.guide.lead(step);
  }

  protected later(): void {
    this.guideDeclined.set(true);
    afterNextRender(() => this.closeButton()?.nativeElement.focus(), { injector: this.injector });
  }

  private hide(): void {
    if (this.greeting.speaking()) this.greeting.stopSpeaking();
    this.greeting.dismiss();
  }
}
