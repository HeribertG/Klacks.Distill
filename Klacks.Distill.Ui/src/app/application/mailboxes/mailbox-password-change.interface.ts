// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MailboxTestOutcome } from './mailbox-test-outcome.interface';

/**
 * What a password change came to. When the new password was stored, the connection test that followed is in outcome;
 * when it was not stored, errorKey says why (null for a 401, which the sign-in page takes over).
 * @param stored - True when the API accepted the new password
 * @param errorKey - i18n key of the reason the password was not stored
 * @param outcome - The connection test after the change, null when the password was not stored
 */
export interface MailboxPasswordChange {
  readonly stored: boolean;
  readonly errorKey: string | null;
  readonly outcome: MailboxTestOutcome | null;
}
