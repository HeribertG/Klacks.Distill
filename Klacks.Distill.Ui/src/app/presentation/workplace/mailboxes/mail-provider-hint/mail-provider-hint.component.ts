// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows what a mail provider wants as the password of a mail program: one sentence and the help pages of the provider, each
 * opening in a new tab without access to Distill (noopener, noreferrer). The links come from mailProviderHint, which lets only
 * https links to the allowed help hosts through.
 * @param hint - The hint of the provider of the mail server
 * @param hintId - The id of the hint, so a field can name it in aria-describedby; unique on the page
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { MailProviderHint } from '../../../../domain/models/mailboxes/mail-provider-hint.interface';

@Component({
  selector: 'app-mail-provider-hint',
  imports: [TranslateModule],
  templateUrl: './mail-provider-hint.component.html',
  styleUrl: './mail-provider-hint.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MailProviderHintComponent {
  readonly hint = input.required<MailProviderHint>();
  readonly hintId = input.required<string>();
}
