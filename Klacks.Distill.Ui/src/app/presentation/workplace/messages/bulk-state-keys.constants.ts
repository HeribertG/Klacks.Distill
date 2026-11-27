// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BulkState } from '../../../domain/models/messages/bulk-state.type';

export const BULK_STATE_KEYS: Readonly<Record<BulkState, string>> = {
  waiting: 'messages.bulk.state.waiting',
  done: 'messages.bulk.state.done',
  pending: 'messages.bulk.state.pending',
};

export const BULK_LEGEND_STATES: readonly BulkState[] = ['waiting', 'done', 'pending'];

export const BULK_LEGEND_KEYS: Readonly<Record<BulkState, string>> = {
  waiting: 'messages.bulk.legend.waiting',
  done: 'messages.bulk.legend.done',
  pending: 'messages.bulk.legend.pending',
};
