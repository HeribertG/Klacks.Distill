// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ImportanceDistribution } from '../../../domain/models/dashboard/importance-distribution.interface';

export const UNKNOWN_OUTCOME_KEY = 'dashboard.run.outcome-unknown';
export const ACCOUNT_LABEL_KEY = 'dashboard.accounts.label';
export const ACCOUNT_LABEL_NEW_KEY = 'dashboard.accounts.label-new';

export const IMPORTANCE_LEVELS: readonly { readonly level: keyof ImportanceDistribution; readonly key: string }[] = [
  { level: 'high', key: 'dashboard.importance.high' },
  { level: 'mid', key: 'dashboard.importance.mid' },
  { level: 'low', key: 'dashboard.importance.low' },
];
