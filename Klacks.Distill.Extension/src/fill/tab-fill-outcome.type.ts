// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { FillOutcome } from './fill-outcome.type.js';

export type TabFillOutcome = FillOutcome | 'locked' | 'no-entry' | 'not-allowed';
