// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text of a refused Mastodon write: the sentence for the status, with the wait from Retry-After in words of the UI language
 * for a 429 and the rights by name for a 412 (the rights the key lacks, the rights of its application that are not read-only).
 * Every part is plain text; no text of the answer is shown.
 * @param refusal - The refusal to show
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { MastodonRefusal } from '../../../../application/mastodon/mastodon-refusal.interface';
import { LanguageService } from '../../../../application/preferences/language.service';
import { formatDuration } from '../../../../domain/helpers/duration-format.helper';

const SCOPE_SEPARATOR = ', ';
const NO_WAIT = '';

@Component({
  selector: 'app-mastodon-refusal',
  imports: [TranslateModule],
  templateUrl: './mastodon-refusal.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MastodonRefusalComponent {
  private readonly language = inject(LanguageService).language;

  readonly refusal = input.required<MastodonRefusal>();

  readonly params = computed(() => {
    const refusal = this.refusal();
    return {
      wait: refusal.retryAfterSeconds === null ? NO_WAIT : formatDuration(refusal.retryAfterSeconds, this.language()),
      missing: refusal.missingScopes.join(SCOPE_SEPARATOR),
      writable: refusal.writableScopes.join(SCOPE_SEPARATOR),
    };
  });
}
