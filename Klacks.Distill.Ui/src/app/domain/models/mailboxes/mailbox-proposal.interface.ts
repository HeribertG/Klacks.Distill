// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MailboxProposalKind } from './mailbox-proposal-kind.type';
import { MailboxProposalSource } from './mailbox-proposal-source.type';

export interface MailboxProposal {
  readonly address: string;
  readonly domain: string;
  readonly kind: MailboxProposalKind;
  readonly source: MailboxProposalSource;
  readonly providerName: string | null;
  readonly host: string | null;
  readonly port: number | null;
  readonly useSsl: boolean | null;
  readonly userName: string;
  readonly appPasswordLikely: boolean;
  readonly microsoftSignInConfigured: boolean;
}
