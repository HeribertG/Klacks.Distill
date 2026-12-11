// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The explain icon next to an explanation or a hint: a click asks the assistant the fixed question of its topic, and the answer
 * appears in the conversation of the assistant bar. Only the topic is sent, never a value of the page. The icon keeps its place at
 * all times (no layout shift): while no assistant bar is there it is invisible and out of the tab order, and while the assistant
 * answers another question it stays visible but marked disabled (aria-disabled, so its tooltip with the reason still shows) and a
 * click does nothing.
 * @param topic - The topic whose question the icon asks
 * @param describedBy - The id of the text the icon belongs to, so a screen reader names the topic; null when the icon sits in it
 */
import { ChangeDetectionStrategy, Component, inject, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantExplainService } from '../../../application/assistant/assistant-explain.service';
import { EXPLAIN_ASK_KEY, EXPLAIN_BUSY_KEY } from '../../../domain/constants/explain-topics.constants';
import { ExplainTopic } from '../../../domain/models/assistant/explain-topic.type';
import { IconCommandDirective } from '../icon-command/icon-command.directive';
import { EXPLAIN_BUTTON_ICONS } from './explain-button-icons.constants';

@Component({
  selector: 'app-explain-button',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './explain-button.component.html',
  styleUrl: './explain-button.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: { '[class.explain-unavailable]': '!explain.available()' },
})
export class ExplainButtonComponent {
  readonly topic = input.required<ExplainTopic>();
  readonly describedBy = input<string | null>(null);

  protected readonly explain = inject(AssistantExplainService);
  protected readonly icons = EXPLAIN_BUTTON_ICONS;
  protected readonly askKey = EXPLAIN_ASK_KEY;
  protected readonly busyKey = EXPLAIN_BUSY_KEY;

  protected ask(): void {
    this.explain.ask(this.topic());
  }
}
