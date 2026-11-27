// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { CounterRow } from './counter-row.interface';

export interface CounterGroups {
  readonly active: readonly CounterRow[];
  readonly zero: readonly CounterRow[];
}
