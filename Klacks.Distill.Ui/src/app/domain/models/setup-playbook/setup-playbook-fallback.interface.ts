// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface SetupPlaybookFallback {
  readonly reason: string;
  readonly serial: number;
  readonly pending: boolean;
}
