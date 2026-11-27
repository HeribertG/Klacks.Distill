// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface MailboxServerDraft {
  readonly host: string;
  readonly port: number | null;
  readonly useSsl: boolean;
  readonly userName: string;
}
