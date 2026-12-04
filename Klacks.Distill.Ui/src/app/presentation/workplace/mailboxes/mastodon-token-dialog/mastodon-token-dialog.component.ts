// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to renew the key of a Mastodon account, with where the key is found at the instance and what to do when the
 * application was deleted there. The key field is write-only, as when adding: emptied before the request leaves (so also after
 * every answer), on cancel and when the dialog is destroyed; a key that is empty, of the wrong length or with a hidden character is
 * never sent. The field is frozen while the key is checked; after every answer the field is emptied again and a shown key is
 * hidden. The new key must belong to the same account on the same instance; otherwise the API refuses it and the dialog says so
 * without any id. When the key is stored, a toast says so and that the connection is checked now, and the dialog closes with true
 * (the page then checks the connection and, when that fails, says in the row that the key is stored anyway). When the account is
 * gone or the session ended, it closes by itself. While the request runs it cannot be closed or sent again; the answer is handled
 * only after busy is false again, because closing asks the opener, which refuses while busy() is true. Open it with
 * openGuardedDialog and the injector of the page, so it shares the page service.
 * @param target - The account whose key is renewed, set by configure()
 * @param identity - The hidden user name next to the key field: "mastodon-token:" and the name of the account, never the owner
 * @param token - The text of the key field; never kept after a send
 * @param busy - True while the key is sent and checked at the instance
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
import { MastodonTokenRenewal } from '../../../../application/mailboxes/mastodon-token-renewal.interface';
import { MastodonRefusal } from '../../../../application/mastodon/mastodon-refusal.interface';
import { MastodonConstants } from '../../../../domain/constants/mastodon.constants';
import { mastodonTokenErrorKey } from '../../../../domain/helpers/mastodon-token.helper';
import { mastodonTokenIdentity } from '../../../../domain/helpers/secret-identity.helper';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../shared/username-hint/username-hint.component';
import { ToastService } from '../../../toast/toast.service';
import { MastodonRefusalComponent } from '../mastodon-refusal/mastodon-refusal.component';
import { MastodonTokenTarget } from './mastodon-token-target.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const DONE_KEY = 'mastodon-token.done';

@Component({
  selector: 'app-mastodon-token-dialog',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent, MastodonRefusalComponent, ExplanationComponent],
  templateUrl: './mastodon-token-dialog.component.html',
  styleUrl: './mastodon-token-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MastodonTokenDialogComponent {
  private readonly page = inject(MailboxesPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly tokenInput = viewChild(PasswordInputComponent);

  readonly activeModal = inject(NgbActiveModal);
  readonly tokenMaxLength = MastodonConstants.TOKEN_MAX_LENGTH;

  readonly target = signal<MastodonTokenTarget | null>(null);
  readonly identity = computed(() => mastodonTokenIdentity(this.target()?.displayName ?? ''));
  readonly token = signal('');
  readonly busy = signal(false);
  readonly localErrorKey = signal<string | null>(null);
  readonly refusal = signal<MastodonRefusal | null>(null);
  readonly invalid = computed(() => this.localErrorKey() !== null || this.refusal() !== null);

  constructor() {
    this.destroyRef.onDestroy(() => this.token.set(''));
  }

  configure(target: MastodonTokenTarget): void {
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
    const problem = mastodonTokenErrorKey(typed);
    this.localErrorKey.set(problem);
    if (problem !== null) return;
    this.busy.set(true);
    this.page
      .renewMastodonToken(target.accountId, typed.trim())
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((renewal) => {
        this.busy.set(false);
        this.finish(renewal, target);
      });
  }

  private finish(renewal: MastodonTokenRenewal, target: MastodonTokenTarget): void {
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
