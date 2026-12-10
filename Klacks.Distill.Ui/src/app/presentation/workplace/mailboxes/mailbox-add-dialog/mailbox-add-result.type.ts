// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type MailboxAddResult =
  | { readonly outcome: 'created'; readonly accountId: string }
  | { readonly outcome: 'microsoft'; readonly displayName: string; readonly mailboxAddress: string }
  | {
      readonly outcome: 'change-password';
      readonly accountId: string;
      readonly displayName: string;
      readonly userName: string;
      readonly host: string;
    };
