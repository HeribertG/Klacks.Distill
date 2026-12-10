// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog for adding a mailbox in steps: the mail address (Distill proposes the server), then the server shown as a known
 * provider, as recognised from the mail exchanger (MX) records of the domain, or as a guess, with the domain the API read from
 * the address, to confirm or correct, then the password next to a read-only summary of exactly the server it goes to. A
 * mailbox Distill cannot read (for example Proton Mail) stays on the address step with a note that says why. For a known mail
 * server the password step shows what that provider wants as the password, with its help pages, instead of the general
 * app-password explanation; the same hint follows a rejected password in the result. No password field exists before the server is confirmed. The
 * password lives in the field only while it is typed: it is emptied before the request leaves, on every way back, on
 * cancel and when the dialog is destroyed. The connection is tested right after the mailbox is created, with the result
 * in plain words. A Microsoft mailbox (recognised from the address or chosen by hand for Microsoft 365) is handed back to
 * the page, which opens the device-code sign-in; when the Microsoft sign-in is not set up, that is said as soon as the
 * address leads there, the reader chooses Microsoft 365 or types a Microsoft server, and never for another address. When the session ends, the new mailbox is gone or the page behind the dialog has ended (browser back), the
 * dialog closes by itself; while the check of the new mailbox runs after the page ended, a close button is shown, so the
 * check step is never a dead end. Open it with openGuardedDialog, the page's injector and dismissWhenOwnerEnds false (it
 * reacts to the end of the page itself). On every step change the focus moves into the new step (its
 * first field, or the close button of the result), so Esc and Tab keep working after Enter or Back removed the old field.
 * @param address - The typed mail address
 * @param displayName - The typed name of the mailbox; empty = the address
 * @param draft - The server details as typed on the server step; the encryption is chosen between "from the start" (port 993
 * usual) and STARTTLS (port 143 usual), both encrypted, and the port follows the choice until the reader typed a port
 * @param password - The text of the password field; never kept after a send
 * @param passwordIdentity - The hidden user name next to the password field: the mailbox user name that is sent, never the owner
 * @param busy - True while a request of the dialog runs (proposal, create, connection test)
 * @param unsupportedProvider - Name of the provider of a mailbox Distill cannot read; null when there is none
 * @param providerHint - What the provider of the confirmed server wants as the password; null for a server without a hint
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  signal,
  untracked,
} from '@angular/core';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { MailboxAddFlowService } from '../../../../application/mailboxes/mailbox-add-flow.service';
import { MailboxAddStep } from '../../../../application/mailboxes/mailbox-add-step.type';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { CONNECTION_TEST_KEYS } from '../../../../application/mailboxes/mailbox-text-keys.constants';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import {
  addressErrorKey,
  mailboxDisplayName,
  portAfterEncryptionChange,
  serverDraftErrorKey,
  toMailboxServer,
} from '../../../../domain/helpers/mailbox-form.helper';
import { isMicrosoftMailHost } from '../../../../domain/helpers/mail-host.helper';
import { mailProviderHint } from '../../../../domain/helpers/mail-provider-hint.helper';
import { mailboxIdentity } from '../../../../domain/helpers/secret-identity.helper';
import { MailboxProposal } from '../../../../domain/models/mailboxes/mailbox-proposal.interface';
import { MailboxServerDraft } from '../../../../domain/models/mailboxes/mailbox-server-draft.interface';
import { PasswordInputComponent } from '../../../shared/password-input/password-input.component';
import { SignInHaltReleaseComponent } from '../../../shared/sign-in-halt-release/sign-in-halt-release.component';
import { UsernameHintComponent } from '../../../shared/username-hint/username-hint.component';
import { MailboxAddResult } from './mailbox-add-result.type';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';
import { MailProviderHintComponent } from '../mail-provider-hint/mail-provider-hint.component';
import { PasswordRejectionTextPipe } from '../../../shared/pipes/password-rejection-text.pipe';

const MICROSOFT_NOT_CONFIGURED_KEY = 'device-code.error.not-configured';
const PASSWORD_MISSING_KEY = 'mailbox-password.error.empty';
const PUNYCODE_PREFIX = 'xn--';
const EMPTY_DRAFT: MailboxServerDraft = { host: '', port: MailboxLimits.DEFAULT_IMAP_PORT, useSsl: true, userName: '' };
const STEP_FOCUS_IDS: Partial<Record<MailboxAddStep, string>> = {
  address: 'mailbox-add-address',
  server: 'mailbox-add-host',
  result: 'mailbox-add-done',
};

@Component({
  selector: 'app-mailbox-add-dialog',
  imports: [TranslateModule, PasswordInputComponent, UsernameHintComponent, ExplanationComponent, SignInHaltReleaseComponent, MailProviderHintComponent, PasswordRejectionTextPipe],
  providers: [MailboxAddFlowService],
  templateUrl: './mailbox-add-dialog.component.html',
  styleUrl: './mailbox-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MailboxAddDialogComponent {
  readonly flow = inject(MailboxAddFlowService);
  private readonly page = inject(MailboxesPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private left = false;

  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly addressMaxLength = MailboxLimits.ADDRESS_MAX_LENGTH;
  readonly hostMaxLength = MailboxLimits.HOST_MAX_LENGTH;
  readonly passwordMaxLength = MailboxLimits.PASSWORD_MAX_LENGTH;
  readonly minPort = MailboxLimits.MIN_PORT;
  readonly maxPort = MailboxLimits.MAX_PORT;

  readonly address = signal('');
  readonly displayName = signal('');
  readonly draft = signal<MailboxServerDraft>(EMPTY_DRAFT);
  private readonly portTyped = signal(false);
  readonly password = signal('');
  readonly localErrorKey = signal<string | null>(null);
  readonly unsupportedProvider = signal<string | null>(null);

  readonly pageGone = this.page.gone;
  readonly passwordIdentity = computed(() => mailboxIdentity(this.flow.server()?.userName ?? ''));
  readonly errorKey = computed(() => this.localErrorKey() ?? this.flow.errorKey());
  readonly busy = computed(() => this.flow.busy() || this.flow.testing());
  readonly providerLabel = computed(() => {
    const proposal = this.flow.proposal();
    return proposal ? (proposal.providerName ?? proposal.domain) : '';
  });
  readonly punycodeDomain = computed(() => this.flow.proposal()?.domain.includes(PUNYCODE_PREFIX) ?? false);
  private readonly microsoftChosen = signal(false);
  readonly showMicrosoftNote = computed(
    () =>
      !(this.flow.proposal()?.microsoftSignInConfigured ?? false) && (this.microsoftChosen() || isMicrosoftMailHost(this.draft().host)),
  );
  readonly outcomeParams = computed(() => ({ count: this.flow.outcome()?.messageCount ?? 0 }));
  readonly passwordRejected = computed(() => this.flow.outcome()?.key === CONNECTION_TEST_KEYS.AuthenticationFailed);
  readonly providerHint = computed(() => mailProviderHint(this.flow.server()?.host));
  readonly passwordDescribedBy = computed(() =>
    ['mailbox-add-summary', this.passwordHintId(), 'mailbox-add-error'].filter((id) => id !== null).join(' '),
  );

  constructor() {
    effect(() => {
      if (this.flow.sessionEnded() || this.flow.endedWithoutResult() || this.page.gone()) untracked(() => this.leave());
    });
    inject(DestroyRef).onDestroy(() => this.password.set(''));
    this.focusEachNewStep();
  }

  private focusEachNewStep(): void {
    const hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
    const injector = inject(Injector);
    let firstStep = true;
    effect(() => {
      const step = this.flow.step();
      if (firstStep) {
        firstStep = false;
        return;
      }
      const id = STEP_FOCUS_IDS[step];
      if (id === undefined) return;
      afterNextRender(() => hostElement.querySelector<HTMLElement>(`#${id}`)?.focus(), { injector });
    });
  }

  setAddress(value: string): void {
    this.address.set(value);
    this.unsupportedProvider.set(null);
  }

  setDisplayName(value: string): void {
    this.displayName.set(value);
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

  submitAddress(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const key = addressErrorKey(this.address());
    this.localErrorKey.set(key);
    this.unsupportedProvider.set(null);
    if (key !== null) return;
    this.flow.propose(this.address()).subscribe((proposal) => {
      if (proposal === null) return;
      if (proposal.kind === 'Microsoft') {
        this.continueWithMicrosoft(proposal);
        return;
      }
      if (proposal.kind === 'Unsupported') {
        this.unsupportedProvider.set(proposal.providerName ?? proposal.domain);
        return;
      }
      this.portTyped.set(false);
      this.draft.set({
        host: proposal.host ?? '',
        port: proposal.port ?? MailboxLimits.DEFAULT_IMAP_PORT,
        useSsl: proposal.useSsl ?? true,
        userName: proposal.userName,
      });
    });
  }

  chooseMicrosoft365(): void {
    const proposal = this.flow.proposal();
    if (!proposal) return;
    if (!proposal.microsoftSignInConfigured) {
      this.microsoftChosen.set(true);
      return;
    }
    this.continueWithMicrosoft(proposal);
  }

  submitServer(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    const key = serverDraftErrorKey(this.draft());
    this.localErrorKey.set(key);
    if (key !== null) return;
    this.flow.confirmServer(toMailboxServer(this.draft()));
  }

  submitPassword(event: Event): void {
    event.preventDefault();
    if (this.busy() || this.flow.server() === null) return;
    const typed = this.password();
    this.password.set('');
    if (typed.trim() === '') {
      this.localErrorKey.set(PASSWORD_MISSING_KEY);
      return;
    }
    this.localErrorKey.set(null);
    this.flow.create(this.name(), typed);
  }

  backToAddress(): void {
    this.localErrorKey.set(null);
    this.microsoftChosen.set(false);
    this.flow.backToAddress();
  }

  backToServer(): void {
    this.password.set('');
    this.localErrorKey.set(null);
    this.flow.backToServer();
  }

  changePassword(): void {
    const accountId = this.flow.accountId();
    if (accountId) {
      const server = this.flow.server();
      this.activeModal.close({
        outcome: 'change-password',
        accountId,
        displayName: this.name(),
        userName: server?.userName ?? '',
        host: server?.host ?? '',
      } satisfies MailboxAddResult);
    }
  }

  finish(): void {
    const accountId = this.flow.accountId();
    if (accountId) {
      this.activeModal.close({ outcome: 'created', accountId } satisfies MailboxAddResult);
      return;
    }
    this.leave();
  }

  cancel(): void {
    this.leave();
  }

  closeAfterPageEnded(): void {
    this.password.set('');
    this.activeModal.dismiss();
  }

  private continueWithMicrosoft(proposal: MailboxProposal): void {
    if (!proposal.microsoftSignInConfigured) {
      this.localErrorKey.set(MICROSOFT_NOT_CONFIGURED_KEY);
      return;
    }
    this.activeModal.close({ outcome: 'microsoft', displayName: this.name(), mailboxAddress: proposal.address } satisfies MailboxAddResult);
  }

  private passwordHintId(): string | null {
    if (this.providerHint() !== null) return 'mailbox-add-provider-hint';
    return this.flow.proposal()?.appPasswordLikely ? 'mailbox-add-app-password' : null;
  }

  private name(): string {
    return mailboxDisplayName(this.displayName(), this.address());
  }

  private leave(): void {
    this.password.set('');
    if (this.left) return;
    this.left = true;
    this.activeModal.dismiss();
  }
}
