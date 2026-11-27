// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { MailboxState } from './mailbox-state.interface';

export interface MailboxRow {
  readonly account: SourceAccountSummary;
  readonly state: MailboxState;
  readonly lastAttemptFailed: boolean;
}
