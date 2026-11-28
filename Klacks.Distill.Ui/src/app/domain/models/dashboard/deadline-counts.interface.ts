// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface DeadlineCounts {
  readonly overdue: number;
  readonly today: number;
  readonly partial: boolean;
}
