// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The switch of a chat account (Slack or Telegram) that says whether Distill also reads messages that bots and apps address
 * to the user, with what it covers and what it leaves out. It applies in both processing modes and is never locked by the AI
 * permission. On request it adds the note when a change takes effect (the Slack text: off at once, on from the next pass,
 * nothing fetched later).
 * @param includeBotMessages - Two-way bound switch
 * @param idPrefix - Prefix of the element ids, unique within the dialog
 * @param timingNote - True to show when a change takes effect
 * @param disabled - True while the dialog saves
 * @param hintKey - i18n key of what the switch covers
 * @param timingKey - i18n key of when a change takes effect
 */
import { ChangeDetectionStrategy, Component, computed, input, model } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { BOT_MESSAGES_HINT_KEY, BOT_MESSAGES_TIMING_KEY } from '../processing-mode-text-keys.constants';

const SWITCH_SUFFIX = '-bot-messages';
const HINT_SUFFIX = '-bot-messages-hint';
const TIMING_SUFFIX = '-bot-messages-timing';

@Component({
  selector: 'app-bot-messages-switch',
  imports: [TranslateModule],
  templateUrl: './bot-messages-switch.component.html',
  styleUrl: './bot-messages-switch.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BotMessagesSwitchComponent {
  readonly includeBotMessages = model.required<boolean>();
  readonly idPrefix = input.required<string>();
  readonly timingNote = input(false);
  readonly disabled = input(false);
  readonly hintKey = input(BOT_MESSAGES_HINT_KEY);
  readonly timingKey = input(BOT_MESSAGES_TIMING_KEY);

  protected readonly switchId = computed(() => this.idPrefix() + SWITCH_SUFFIX);
  protected readonly hintId = computed(() => this.idPrefix() + HINT_SUFFIX);
  protected readonly timingId = computed(() => this.idPrefix() + TIMING_SUFFIX);
  protected readonly describedBy = computed(() => (this.timingNote() ? `${this.hintId()} ${this.timingId()}` : this.hintId()));

  protected set(value: boolean): void {
    this.includeBotMessages.set(value);
  }
}
