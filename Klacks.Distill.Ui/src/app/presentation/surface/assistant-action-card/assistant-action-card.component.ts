// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One card of an assistant action in the transcript: what it does (from the fixed value domain; a daily token limit of 0 reads "AI
 * off"), the topics of its notes as Distill read them, where it stands, and its commands as icons with tooltips: confirm and cancel
 * while it waits, undo after it ran when the server offers it. The card never shows text of the model.
 * @param card - The card to show
 * @param busy - Another card command or a turn is running; the commands are disabled
 */
import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { actionStateKey, actionTextKey } from '../../../domain/helpers/assistant-action.helper';
import { AssistantActionCard } from '../../../domain/models/assistant/assistant-action-card.interface';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ASSISTANT_ACTION_CARD_ICONS } from './assistant-action-card-icons.constants';

@Component({
  selector: 'app-assistant-action-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './assistant-action-card.component.html',
  styleUrl: './assistant-action-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AssistantActionCardComponent {
  readonly card = input.required<AssistantActionCard>();
  readonly busy = input(false);
  readonly confirmed = output<void>();
  readonly cancelled = output<void>();
  readonly undone = output<void>();

  protected readonly icons = ASSISTANT_ACTION_CARD_ICONS;
  protected readonly textKey = computed(() => actionTextKey(this.card()));
  protected readonly stateKey = computed(() => actionStateKey(this.card()));
  protected readonly pending = computed(() => this.card().state === 'pending');
}
