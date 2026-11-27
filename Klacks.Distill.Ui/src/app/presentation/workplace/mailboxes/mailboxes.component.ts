// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page "Postfächer": the mailboxes with their sign-in kind, last read time and state in plain words, adding a mailbox
 * from its mail address (a dialog; a Microsoft mailbox goes on to the sign-in by code), a connection test per mailbox (the
 * result stands in the row), a new Microsoft sign-in for a Microsoft mailbox, the password change of a password mailbox (a
 * dialog, followed by a connection test) and delete (asked first; only Distill's own copy and its notes go, nothing happens
 * in the mailbox itself). While a dialog has a request running it cannot be closed, except when the session has ended.
 * Names, addresses and server names come from outside and are only shown as text. The state and the actions live in the
 * page service, which ends with the page; the dialogs share it through the injector of this page.
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, Injector, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { MailboxRow } from '../../../application/mailboxes/mailbox-row.interface';
import { mailboxState } from '../../../application/mailboxes/mailbox-state.helper';
import { MailboxesPageService } from '../../../application/mailboxes/mailboxes-page.service';
import { LanguageService } from '../../../application/preferences/language.service';
import { SessionService } from '../../../application/session/session.service';
import { SessionState } from '../../../domain/models/session/session-state.type';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { ToastService } from '../../toast/toast.service';
import { DeviceCodeDialogRequest } from './device-code-dialog/device-code-dialog-request.type';
import { DeviceCodeDialogResult } from './device-code-dialog/device-code-dialog-result.interface';
import { DeviceCodeDialogComponent } from './device-code-dialog/device-code-dialog.component';
import { MailboxAddDialogComponent } from './mailbox-add-dialog/mailbox-add-dialog.component';
import { MailboxAddResult } from './mailbox-add-dialog/mailbox-add-result.type';
import { MailboxPasswordDialogComponent } from './mailbox-password-dialog/mailbox-password-dialog.component';
import { MailboxPasswordTarget } from './mailbox-password-dialog/mailbox-password-target.interface';

const DELETE_TITLE_KEY = 'mailboxes.delete.title';
const DELETE_MESSAGE_KEY = 'mailboxes.delete.message';
const DELETE_CONFIRM_KEY = 'mailboxes.delete.confirm';
const DELETE_DONE_KEY = 'mailboxes.delete.done';
const SIGN_IN_ADDED_KEY = 'device-code.added';
const SIGN_IN_RENEWED_KEY = 'device-code.renewed';
const SESSION_ENDED: SessionState = 'SignedOut';
const PASSWORD_DIALOG_TITLE_ID = 'mailbox-password-title';
const ADD_DIALOG_TITLE_ID = 'mailbox-add-title';
const SIGN_IN_DIALOG_TITLE_ID = 'device-code-title';
const CONFIRM_DIALOG_TITLE_ID = 'confirm-dialog-title';
const LARGE_DIALOG = 'lg';
const STATIC_BACKDROP = 'static';

@Component({
  selector: 'app-mailboxes',
  imports: [TranslateModule, TimestampPipe],
  providers: [MailboxesPageService],
  templateUrl: './mailboxes.component.html',
  styleUrl: './mailboxes.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class MailboxesComponent implements OnInit {
  protected readonly page = inject(MailboxesPageService);
  protected readonly language = inject(LanguageService).language;
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly translate = inject(TranslateService);
  private readonly toast = inject(ToastService);
  private readonly session = inject(SessionService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly rows = computed<readonly MailboxRow[]>(() =>
    this.page.accounts().map((account) => ({ account, state: mailboxState(account) })),
  );

  ngOnInit(): void {
    this.page.load();
  }

  protected isMicrosoft(account: SourceAccountSummary): boolean {
    return account.authKind === 'MicrosoftOAuth';
  }

  protected isBusy(account: SourceAccountSummary): boolean {
    return this.page.activity()[account.id] !== undefined;
  }

  protected isChecking(account: SourceAccountSummary): boolean {
    const activity = this.page.activity()[account.id];
    return activity === 'testing' || activity === 'saving-password';
  }

  protected test(account: SourceAccountSummary): void {
    this.page.test(account.id);
  }

  protected add(): void {
    const dialog = this.modal.open(MailboxAddDialogComponent, {
      size: LARGE_DIALOG,
      backdrop: STATIC_BACKDROP,
      injector: this.injector,
      ariaLabelledBy: ADD_DIALOG_TITLE_ID,
      beforeDismiss: () => !(dialog.componentInstance as MailboxAddDialogComponent).busy() || this.sessionEnded() || this.page.gone(),
    });
    dialog.result.then(
      (result: MailboxAddResult) => this.afterAdd(result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  protected signInAgain(account: SourceAccountSummary): void {
    this.openSignIn({ mode: 'renew', accountId: account.id, displayName: account.displayName });
  }

  protected changePassword(account: SourceAccountSummary): void {
    this.openPassword({ accountId: account.id, displayName: account.displayName, userName: account.userName });
  }

  protected remove(account: SourceAccountSummary): void {
    const dialog = this.modal.open(ConfirmDialogComponent, { ariaLabelledBy: CONFIRM_DIALOG_TITLE_ID });
    (dialog.componentInstance as ConfirmDialogComponent).configure({
      titleKey: DELETE_TITLE_KEY,
      message: this.translate.instant(DELETE_MESSAGE_KEY, { name: account.displayName }),
      confirmKey: DELETE_CONFIRM_KEY,
    });
    dialog.result.then(
      () => this.delete(account),
      () => undefined,
    );
  }

  private afterAdd(result: MailboxAddResult): void {
    if (this.page.gone()) return;
    this.page.load();
    if (result.outcome === 'microsoft') {
      this.openSignIn({ mode: 'new', displayName: result.displayName, mailboxAddress: result.mailboxAddress });
    } else if (result.outcome === 'change-password') {
      this.openPassword({ accountId: result.accountId, displayName: result.displayName, userName: result.userName });
    }
  }

  private openSignIn(request: DeviceCodeDialogRequest): void {
    const dialog = this.modal.open(DeviceCodeDialogComponent, {
      size: LARGE_DIALOG,
      backdrop: STATIC_BACKDROP,
      injector: this.injector,
      ariaLabelledBy: SIGN_IN_DIALOG_TITLE_ID,
      beforeDismiss: () => this.sessionEnded() || this.page.gone() || (dialog.componentInstance as DeviceCodeDialogComponent).allowDismiss(),
    });
    (dialog.componentInstance as DeviceCodeDialogComponent).configure(request);
    dialog.result.then(
      (result: DeviceCodeDialogResult) => this.afterSignIn(request, result),
      () => this.reloadUnlessSignedOut(),
    );
  }

  private afterSignIn(request: DeviceCodeDialogRequest, result: DeviceCodeDialogResult): void {
    const key = result.completion.renewed ? SIGN_IN_RENEWED_KEY : SIGN_IN_ADDED_KEY;
    this.toast.showSuccess(this.translate.instant(key, { name: request.displayName }));
    if (this.page.gone()) return;
    if (result.testConnection) {
      this.page.test(result.completion.accountId);
    } else {
      this.page.load();
    }
  }

  private openPassword(target: MailboxPasswordTarget): void {
    const dialog = this.modal.open(MailboxPasswordDialogComponent, {
      injector: this.injector,
      ariaLabelledBy: PASSWORD_DIALOG_TITLE_ID,
      beforeDismiss: () => !(dialog.componentInstance as MailboxPasswordDialogComponent).busy() || this.sessionEnded(),
    });
    (dialog.componentInstance as MailboxPasswordDialogComponent).configure(target);
  }

  private reloadUnlessSignedOut(): void {
    if (!this.sessionEnded() && !this.page.gone()) this.page.load();
  }

  private sessionEnded(): boolean {
    return this.session.state() === SESSION_ENDED;
  }

  private delete(account: SourceAccountSummary): void {
    this.page
      .remove(account.id)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((removed) => {
        if (removed) {
          this.toast.showSuccess(this.translate.instant(DELETE_DONE_KEY, { name: account.displayName }));
        }
      });
  }
}
