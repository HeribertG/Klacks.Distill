// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DeadlineState } from '../../../domain/models/notes/deadline-state.type';

export const DEADLINE_KEYS: Readonly<Record<DeadlineState, string>> = {
  overdue: 'notes.deadline-overdue',
  today: 'notes.deadline-today',
  later: 'notes.deadline',
};
