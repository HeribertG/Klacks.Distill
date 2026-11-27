// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface MailboxState {
  readonly key: string;
  readonly detail: string | null;
  readonly needsAttention: boolean;
}
