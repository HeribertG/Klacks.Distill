// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text of a refused Slack write: the sentence for the status, with the wait from Retry-After in words of the UI language
 * for a 429 and the missing permissions by name for a 412. Every part is plain text; no text of the answer is shown.
 * @param refusal - The refusal to show
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { LanguageService } from '../../../../application/preferences/language.service';
import { SlackRefusal } from '../../../../application/slack/slack-refusal.interface';
import { formatDuration } from '../../../../domain/helpers/duration-format.helper';

const SCOPE_SEPARATOR = ', ';
const NO_WAIT = '';

@Component({
  selector: 'app-slack-refusal',
  imports: [TranslateModule],
  templateUrl: './slack-refusal.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SlackRefusalComponent {
  private readonly language = inject(LanguageService).language;

  readonly refusal = input.required<SlackRefusal>();

  readonly params = computed(() => {
    const refusal = this.refusal();
    return {
      wait: refusal.retryAfterSeconds === null ? NO_WAIT : formatDuration(refusal.retryAfterSeconds, this.language()),
      scopes: refusal.missingScopes.join(SCOPE_SEPARATOR),
    };
  });
}
