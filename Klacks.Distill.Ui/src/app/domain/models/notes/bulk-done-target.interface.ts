// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BulkDoneState } from './bulk-done-state.type';

export interface BulkDoneTarget {
  readonly state: BulkDoneState;
  readonly count: number;
  readonly listedAtUtc: string;
  readonly digest: string;
}
