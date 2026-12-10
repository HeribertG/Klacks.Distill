// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface MailboxConnectionTarget {
  readonly accountId: string;
  readonly displayName: string;
  readonly host: string;
  readonly port: number;
  readonly useSsl: boolean;
  readonly userName: string;
}
