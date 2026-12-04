// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A long explanation text that can be collapsed: closed it shows only an arrow, its short title and a speaker; open it shows the
 * whole text below. The text stays in the page while closed (hidden), so a field that names it in aria-describedby keeps its
 * description. The speaker is one button whose icon and label follow the state, so it keeps the keyboard focus: it reads the
 * whole text aloud whether the explanation is open or closed, without opening it, and shows a stop icon while it reads. While the
 * voice is not ready it stays visible but marked disabled (aria-disabled, so its tooltip with the reason still shows) and a click
 * does nothing. The explanation starts closed until the owner opens it; then it stays open (ExplanationStateService).
 * @param explanationId - The id of the text element and the key under which its open state is remembered; unique on the page
 * @param title - The translated short title shown while closed
 * @param text - The translated explanation text
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { ExplanationStateService } from '../../../application/preferences/explanation-state.service';
import { IconCommandDirective } from '../icon-command/icon-command.directive';
import { EXPLANATION_ICONS } from './explanation-icons.constants';

@Component({
  selector: 'app-explanation',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './explanation.component.html',
  styleUrl: './explanation.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ExplanationComponent {
  readonly explanationId = input.required<string>();
  readonly title = input.required<string>();
  readonly text = input.required<string>();

  private readonly state = inject(ExplanationStateService);
  private readonly speech = inject(AssistantSpeechService);

  protected readonly icons = EXPLANATION_ICONS;
  protected readonly expanded = computed(() => this.state.isExpanded(this.explanationId()));
  protected readonly reading = computed(() => this.speech.explanationSpoken() === this.explanationId());
  protected readonly voiceReady = computed(() => this.speech.status()?.ready === true);
  protected readonly speakerLabel = computed(() => {
    if (this.reading()) return 'common.explanation.stop';
    return this.voiceReady() ? 'common.explanation.read' : 'common.explanation.voice-not-ready';
  });

  protected toggle(): void {
    this.state.toggle(this.explanationId());
  }

  protected read(): void {
    if (!this.voiceReady()) return;
    this.speech.readExplanation(this.explanationId(), this.text());
  }

  protected stop(): void {
    this.speech.stop();
  }
}
