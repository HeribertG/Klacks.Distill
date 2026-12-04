// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to renew the key of a Slack account, with where the key is found at Slack and what to do when the app was removed
 * there. The key field is the same as when adding: write-only, emptied before the request leaves (so also after every
 * answer), on cancel and when the dialog is destroyed; a key that is empty or not a user token is never sent. The
 * field is frozen while the key is checked; after every answer the field is emptied again and a shown key is hidden. The new key
 * must belong to the same workspace and the same Slack user; otherwise the API refuses it and the dialog says so without
 * any id. When the key is stored, a toast says so and that the connection is checked now, and the dialog closes with true
 * (the page then checks the connection and, when that fails, says in the row that the key is stored anyway).
 * When the account is gone or the session ended (the page or the sign-in page says so), it closes by itself. While the
 * request runs it cannot be closed or sent again; the answer is handled only after busy is false again, because closing
 * asks the opener, which refuses while busy() is true. Open it with openGuardedDialog and the injector of the page, so it shares
 * the page service.
 * @param target - The account whose key is renewed, set by configure()
 * @param identity - The hidden user name next to the key field: "slack-token:" and the name of the account, never the owner
 * @param token - The text of the key field; never kept after a send
 * @param busy - True while the key is sent and checked at Slack
 * @param localErrorKey - i18n key of a problem found before sending; null when there is none
 * @param refusal - Why the API did not store the key; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { MAILBOX_GONE_KEY } from '../../../../application/mailboxes/mailbox-text-keys.constants';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { SlackTokenRenewal } from '../../../../application/mailboxes/slack-token-renewal.interface';
import { SlackRefusal } from '../../../../application/slack/slack-refusal.interface';
import { SlackConstants } from '../../../../domain/constants/slack.constants';
import { slackTokenIdentity } from '../../../../domain/helpers/secret-identity.helper';
import { slackTokenErrorKey } from '../../../../domain/helpers/slack-token.helper';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../shared/username-hint/username-hint.component';
import { ToastService } from '../../../toast/toast.service';
import { SlackRefusalComponent } from '../slack-refusal/slack-refusal.component';
import { SlackTokenTarget } from './slack-token-target.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const DONE_KEY = 'slack-token.done';

@Component({
  selector: 'app-slack-token-dialog',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent, SlackRefusalComponent, ExplanationComponent],
  templateUrl: './slack-token-dialog.component.html',
  styleUrl: './slack-token-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SlackTokenDialogComponent {
  private readonly page = inject(MailboxesPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly tokenInput = viewChild(PasswordInputComponent);

  readonly activeModal = inject(NgbActiveModal);
  readonly tokenMaxLength = SlackConstants.TOKEN_MAX_LENGTH;

  readonly target = signal<SlackTokenTarget | null>(null);
  readonly identity = computed(() => slackTokenIdentity(this.target()?.displayName ?? ''));
  readonly token = signal('');
  readonly busy = signal(false);
  readonly localErrorKey = signal<string | null>(null);
  readonly refusal = signal<SlackRefusal | null>(null);
  readonly invalid = computed(() => this.localErrorKey() !== null || this.refusal() !== null);

  constructor() {
    this.destroyRef.onDestroy(() => this.token.set(''));
  }

  configure(target: SlackTokenTarget): void {
    this.target.set(target);
  }

  cancel(): void {
    this.token.set('');
    this.activeModal.dismiss();
  }

  submit(event: Event): void {
    event.preventDefault();
    const target = this.target();
    if (this.busy() || target === null) return;
    const typed = this.token();
    this.token.set('');
    this.refusal.set(null);
    const problem = slackTokenErrorKey(typed);
    this.localErrorKey.set(problem);
    if (problem !== null) return;
    this.busy.set(true);
    this.page
      .renewSlackToken(target.accountId, typed.trim())
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((renewal) => {
        this.busy.set(false);
        this.finish(renewal, target);
      });
  }

  private finish(renewal: SlackTokenRenewal, target: SlackTokenTarget): void {
    this.token.set('');
    this.tokenInput()?.conceal();
    if (renewal.stored) {
      this.toast.showSuccess(this.translate.instant(DONE_KEY, { name: target.displayName }));
      this.activeModal.close(true);
      return;
    }
    if (renewal.refusal === null || renewal.refusal.key === MAILBOX_GONE_KEY) {
      this.activeModal.dismiss();
      return;
    }
    this.refusal.set(renewal.refusal);
  }
}
