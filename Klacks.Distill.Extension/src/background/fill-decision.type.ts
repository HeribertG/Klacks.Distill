// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { FillMode } from '../fill/fill-mode.type.js';

export type FillDecision =
  | { kind: 'ignore' }
  | { kind: 'abort'; reason: 'timeout' | 'origin-mismatch' }
  | { kind: 'fill'; documentId: string; mode: FillMode };
