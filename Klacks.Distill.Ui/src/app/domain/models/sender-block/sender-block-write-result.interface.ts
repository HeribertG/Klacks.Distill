// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SenderBlockWriteResult {
  readonly subjectErrorKey: string | null;
  readonly errorKey: string | null;
  readonly sessionEnded: boolean;
}
