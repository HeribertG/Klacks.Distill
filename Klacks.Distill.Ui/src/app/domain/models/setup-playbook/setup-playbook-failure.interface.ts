// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SetupPlaybookFailure {
  readonly error: string;
  readonly count: number;
  readonly explain: string | null;
  readonly next: string | null;
  readonly explainKey: string | null;
}
