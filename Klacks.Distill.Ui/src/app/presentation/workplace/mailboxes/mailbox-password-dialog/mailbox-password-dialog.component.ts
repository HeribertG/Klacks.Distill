// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to change the password of a password mailbox. The password is write-only and lives in the field only while it is
 * typed: the field and the model are emptied before the request, after every answer (also a failure), on cancel and when
 * the dialog is destroyed, which is what Esc and a click on the backdrop do. The password never goes into a URL, a toast
 * or a log. While the request and the connection test that follows it run, the dialog cannot be closed or sent again.
 * When the password is stored and the connection works, a toast says so and the dialog closes; when the check fails, the
 * dialog stays open with the reason, and says that the password is stored. When the mailbox is gone or the session ended
 * (the page or the sign-in page says so), it closes by itself; it also closes when the page ends. Open it with
 * openGuardedDialog and the injector of the page, so it shares the page service. When the mail server of the mailbox is one
 * whose provider wants a particular password (for example a Google app password), that is said next to the field, with the
 * help pages of the provider.
 * @param mailbox - The mailbox whose password is changed, set by configure()
 * @param identity - The hidden user name next to the password field: the user name of the mailbox, never the owner
 * @param password - The text of the field; never kept after a send
 * @param busy - True while the password is saved and the connection is checked
 * @param errorKey - i18n key of the reason the password was not stored or the field was empty; null when there is none
 * @param failedCheck - The failed connection check after a stored password; null when there is none
 * @param providerHint - What the provider of the mail server wants as the password; null for a server without a hint
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { MailboxPasswordChange } from '../../../../application/mailboxes/mailbox-password-change.interface';
import { MailboxTestOutcome } from '../../../../application/mailboxes/mailbox-test-outcome.interface';
import { MAILBOX_GONE_KEY } from '../../../../application/mailboxes/mailbox-text-keys.constants';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { mailProviderHint } from '../../../../domain/helpers/mail-provider-hint.helper';
import { mailboxIdentity } from '../../../../domain/helpers/secret-identity.helper';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../shared/username-hint/username-hint.component';
import { ToastService } from '../../../toast/toast.service';
import { MailboxPasswordTarget } from './mailbox-password-target.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';
import { MailProviderHintComponent } from '../mail-provider-hint/mail-provider-hint.component';
import { PasswordRejectionTextPipe } from '../../../shared/pipes/password-rejection-text.pipe';

const EMPTY_PASSWORD_KEY = 'mailbox-password.error.empty';
const DONE_KEY = 'mailbox-password.done';

@Component({
  selector: 'app-mailbox-password-dialog',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent, ExplanationComponent, MailProviderHintComponent, PasswordRejectionTextPipe],
  templateUrl: './mailbox-password-dialog.component.html',
  styleUrl: './mailbox-password-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MailboxPasswordDialogComponent {
  private readonly page = inject(MailboxesPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);
  readonly passwordMaxLength = MailboxLimits.PASSWORD_MAX_LENGTH;

  readonly mailbox = signal<MailboxPasswordTarget | null>(null);
  readonly identity = computed(() => mailboxIdentity(this.mailbox()?.userName ?? ''));
  readonly password = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly failedCheck = signal<MailboxTestOutcome | null>(null);
  readonly providerHint = computed(() => mailProviderHint(this.mailbox()?.host));
  readonly describedBy = computed(() =>
    ['mailbox-password-hint', this.providerHint() === null ? null : 'mailbox-password-provider-hint', 'mailbox-password-status', 'mailbox-password-error']
      .filter((id) => id !== null)
      .join(' '),
  );

  constructor() {
    this.destroyRef.onDestroy(() => this.password.set(''));
  }

  configure(target: MailboxPasswordTarget): void {
    this.mailbox.set(target);
  }

  cancel(): void {
    this.password.set('');
    this.activeModal.dismiss();
  }

  submit(event: Event): void {
    event.preventDefault();
    const target = this.mailbox();
    if (this.busy() || target === null) return;
    const typed = this.password();
    this.password.set('');
    this.errorKey.set(null);
    this.failedCheck.set(null);
    if (typed.trim() === '') {
      this.errorKey.set(EMPTY_PASSWORD_KEY);
      return;
    }
    this.busy.set(true);
    this.page
      .changePassword(target.accountId, typed)
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((change) => {
        this.busy.set(false);
        this.finish(change, target);
      });
  }

  /** Runs after busy is false again, because closing the dialog asks the opener, which refuses while busy() is true. */
  private finish(change: MailboxPasswordChange, target: MailboxPasswordTarget): void {
    if (!change.stored) {
      this.refused(change.errorKey);
      return;
    }
    if (change.outcome === null) {
      this.activeModal.dismiss();
      return;
    }
    if (change.outcome.ok) {
      this.toast.showSuccess(this.translate.instant(DONE_KEY, { name: target.displayName }));
      this.activeModal.close(true);
      return;
    }
    this.failedCheck.set(change.outcome);
  }

  private refused(errorKey: string | null): void {
    if (errorKey === null || errorKey === MAILBOX_GONE_KEY) {
      this.activeModal.dismiss();
      return;
    }
    this.errorKey.set(errorKey);
  }
}
