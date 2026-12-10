// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns the text key of a mailbox test result or last error into the text of a rejected password for the mailbox's mail server
 * (passwordRejectionText): the key to show and the key of the provider's advice, null when there is none.
 */
import { Pipe, PipeTransform } from '@angular/core';
import { passwordRejectionText } from '../../../application/mailboxes/password-rejection-text.helper';
import { PasswordRejectionText } from '../../../application/mailboxes/password-rejection-text.interface';

@Pipe({ name: 'passwordRejectionText' })
export class PasswordRejectionTextPipe implements PipeTransform {
  transform(key: string, host: string | null | undefined): PasswordRejectionText {
    return passwordRejectionText(key, host);
  }
}
