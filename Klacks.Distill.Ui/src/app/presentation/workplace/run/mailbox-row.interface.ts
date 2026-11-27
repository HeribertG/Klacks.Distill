// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MailboxState } from '../../../application/mailboxes/mailbox-state.interface';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';

export interface MailboxRow {
  readonly account: SourceAccountSummary;
  readonly state: MailboxState;
}
