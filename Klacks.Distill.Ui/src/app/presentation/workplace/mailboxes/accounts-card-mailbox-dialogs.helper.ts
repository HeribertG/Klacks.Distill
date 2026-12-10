// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Opens the two dialogs of a password mailbox of the accounts card with the card's injector, so they share its page service:
 * the password change and the change of the connection settings (prefilled with the stored server, port, encryption and user
 * name; a list entry without port or encryption gets the usual 993 with encryption from the start).
 * @param modal - The NgbModal service of the card
 * @param injector - The injector of the card
 * @param target - The mailbox whose password is changed
 * @param account - The list entry of the mailbox whose connection is changed
 */
import { Injector } from '@angular/core';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { MailboxLimits } from '../../../domain/constants/mailbox-limits.constants';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { MailboxConnectionDialogComponent } from './mailbox-connection-dialog/mailbox-connection-dialog.component';
import { MailboxConnectionTarget } from './mailbox-connection-dialog/mailbox-connection-target.interface';
import { MailboxPasswordDialogComponent } from './mailbox-password-dialog/mailbox-password-dialog.component';
import { MailboxPasswordTarget } from './mailbox-password-dialog/mailbox-password-target.interface';

const PASSWORD_DIALOG_TITLE_ID = 'mailbox-password-title';
const CONNECTION_DIALOG_TITLE_ID = 'mailbox-connection-title';

export function openMailboxPasswordDialog(modal: NgbModal, injector: Injector, target: MailboxPasswordTarget): NgbModalRef {
  return openGuardedDialog(modal, MailboxPasswordDialogComponent, {
    injector,
    titleId: PASSWORD_DIALOG_TITLE_ID,
    configure: (dialog) => dialog.configure(target),
  });
}

export function mailboxConnectionTarget(account: SourceAccountSummary): MailboxConnectionTarget {
  return {
    accountId: account.id,
    displayName: account.displayName,
    host: account.host,
    port: account.port ?? MailboxLimits.DEFAULT_IMAP_PORT,
    useSsl: account.useSsl ?? true,
    userName: account.userName,
  };
}

export function openMailboxConnectionDialog(modal: NgbModal, injector: Injector, account: SourceAccountSummary): NgbModalRef {
  const target = mailboxConnectionTarget(account);
  return openGuardedDialog(modal, MailboxConnectionDialogComponent, {
    injector,
    titleId: CONNECTION_DIALOG_TITLE_ID,
    configure: (dialog) => dialog.configure(target),
  });
}
