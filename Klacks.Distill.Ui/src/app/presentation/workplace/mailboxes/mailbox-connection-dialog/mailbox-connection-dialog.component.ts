// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog to change the connection settings of a password mailbox: server, port, encryption and user name, prefilled with the
 * stored values, and optionally a new password. The submit button sends them once; the API tests them first and stores
 * them only when the connection works. Then a toast says so, the dialog closes and the row shows the new result. When the
 * test fails, nothing is changed: the dialog stays open with the reason and, for a rejected password, what the provider of
 * the server wants as the password. A Microsoft mail server is refused before anything is sent (Distill never asks for a
 * Microsoft password), and so is a changed server without a new password (the stored password only ever goes to the stored
 * server). The password lives in the field only while it is typed: it is emptied before the request, after every
 * answer, on cancel and when the dialog is destroyed; it never goes into a URL, a toast or a log. An empty field keeps the
 * stored password. While the request runs, the dialog cannot be closed or sent again. When the mailbox is gone or the session
 * ended, it closes by itself. Open it with openGuardedDialog and the injector of the page, so it shares the page service.
 * @param mailbox - The mailbox whose connection is changed, set by configure()
 * @param draft - The server details as typed; the port follows the encryption choice until the reader typed a port
 * @param password - The text of the password field; never kept after a send
 * @param identity - The hidden user name next to the password field: the user name of the mailbox, never the owner
 * @param busy - True while the settings are tested and saved
 * @param errorKey - i18n key of the reason nothing was sent or the API refused; null when there is none
 * @param failedCheck - The failed test of the new settings, which were therefore not stored; null when there is none
 * @param testedHost - The server the failed test went to
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { MailboxConnectionSave } from '../../../../application/mailboxes/mailbox-connection-save.interface';
import { MailboxTestOutcome } from '../../../../application/mailboxes/mailbox-test-outcome.interface';
import { CONNECTION_TEST_KEYS, MAILBOX_GONE_KEY } from '../../../../application/mailboxes/mailbox-text-keys.constants';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { isMicrosoftMailHost, isSameMailHost } from '../../../../domain/helpers/mail-host.helper';
import { mailProviderHint } from '../../../../domain/helpers/mail-provider-hint.helper';
import { portAfterEncryptionChange, serverDraftErrorKey, toMailboxServer } from '../../../../domain/helpers/mailbox-form.helper';
import { mailboxIdentity } from '../../../../domain/helpers/secret-identity.helper';
import { MailboxServerDraft } from '../../../../domain/models/mailboxes/mailbox-server-draft.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { UsernameHintComponent } from '../../../shared/username-hint/username-hint.component';
import { ToastService } from '../../../toast/toast.service';
import { MailProviderHintComponent } from '../mail-provider-hint/mail-provider-hint.component';
import { MailboxConnectionTarget } from './mailbox-connection-target.interface';
import { PasswordRejectionTextPipe } from '../../../shared/pipes/password-rejection-text.pipe';

const MICROSOFT_HOST_KEY = 'mailbox-connection.error.microsoft-host';
const PASSWORD_REQUIRED_KEY = 'mailbox-connection.error.password-required';
const DONE_KEY = 'mailbox-connection.done';
const EMPTY_DRAFT: MailboxServerDraft = { host: '', port: MailboxLimits.DEFAULT_IMAP_PORT, useSsl: true, userName: '' };

@Component({
  selector: 'app-mailbox-connection-dialog',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent, ExplanationComponent, MailProviderHintComponent, PasswordRejectionTextPipe],
  templateUrl: './mailbox-connection-dialog.component.html',
  styleUrl: './mailbox-connection-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MailboxConnectionDialogComponent {
  private readonly page = inject(MailboxesPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  readonly activeModal = inject(NgbActiveModal);
  readonly hostMaxLength = MailboxLimits.HOST_MAX_LENGTH;
  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly passwordMaxLength = MailboxLimits.PASSWORD_MAX_LENGTH;
  readonly minPort = MailboxLimits.MIN_PORT;
  readonly maxPort = MailboxLimits.MAX_PORT;

  readonly mailbox = signal<MailboxConnectionTarget | null>(null);
  readonly draft = signal<MailboxServerDraft>(EMPTY_DRAFT);
  private readonly portTyped = signal(false);
  readonly password = signal('');
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly failedCheck = signal<MailboxTestOutcome | null>(null);
  readonly testedHost = signal('');

  readonly identity = computed(() => mailboxIdentity(this.draft().userName.trim()));
  readonly passwordRejected = computed(() => this.failedCheck()?.key === CONNECTION_TEST_KEYS.AuthenticationFailed);
  readonly rejectedHint = computed(() => (this.passwordRejected() ? mailProviderHint(this.testedHost()) : null));
  readonly fieldHint = computed(() => (this.rejectedHint() === null ? mailProviderHint(this.draft().host) : null));
  readonly passwordDescribedBy = computed(() =>
    ['mailbox-connection-password-hint', this.fieldHint() === null ? null : 'mailbox-connection-provider-hint', 'mailbox-connection-error']
      .filter((id) => id !== null)
      .join(' '),
  );

  constructor() {
    this.destroyRef.onDestroy(() => this.password.set(''));
  }

  configure(target: MailboxConnectionTarget): void {
    this.mailbox.set(target);
    this.portTyped.set(false);
    this.draft.set({ host: target.host, port: target.port, useSsl: target.useSsl, userName: target.userName });
  }

  setHost(value: string): void {
    this.draft.update((draft) => ({ ...draft, host: value }));
  }

  setPort(value: string): void {
    const text = value.trim();
    this.portTyped.set(true);
    this.draft.update((draft) => ({ ...draft, port: text === '' ? null : Number(text) }));
  }

  setUseSsl(value: boolean): void {
    this.draft.update((draft) => ({ ...draft, useSsl: value, port: portAfterEncryptionChange(draft.port, this.portTyped(), value) }));
  }

  setUserName(value: string): void {
    this.draft.update((draft) => ({ ...draft, userName: value }));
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
    const key = serverDraftErrorKey(this.draft());
    if (key !== null) {
      this.errorKey.set(key);
      return;
    }
    const server = toMailboxServer(this.draft());
    if (isMicrosoftMailHost(server.host)) {
      this.errorKey.set(MICROSOFT_HOST_KEY);
      return;
    }
    if (typed.trim() === '' && !isSameMailHost(server.host, target.host)) {
      this.errorKey.set(PASSWORD_REQUIRED_KEY);
      return;
    }
    this.busy.set(true);
    this.page
      .changeConnection(target.accountId, { ...server, password: typed.trim() === '' ? null : typed })
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.busy.set(false)),
      )
      .subscribe((save) => {
        this.busy.set(false);
        this.password.set('');
        this.finish(save, target, server.host);
      });
  }

  /** Runs after busy is false again, because closing the dialog asks the opener, which refuses while busy() is true. */
  private finish(save: MailboxConnectionSave, target: MailboxConnectionTarget, host: string): void {
    if (save.outcome === null) {
      this.refused(save.errorKey);
      return;
    }
    if (save.saved) {
      this.toast.showSuccess(this.translate.instant(DONE_KEY, { name: target.displayName }));
      this.activeModal.close(true);
      return;
    }
    this.testedHost.set(host);
    this.failedCheck.set(save.outcome);
  }

  private refused(errorKey: string | null): void {
    if (errorKey === null || errorKey === MAILBOX_GONE_KEY) {
      this.activeModal.dismiss();
      return;
    }
    this.errorKey.set(errorKey);
  }
}
