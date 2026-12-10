// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface MailboxPasswordTarget {
  readonly accountId: string;
  readonly displayName: string;
  readonly userName: string;
  readonly host: string;
}
