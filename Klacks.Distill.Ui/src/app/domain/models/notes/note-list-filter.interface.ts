// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteKind } from './note-kind.type';
import { NoteSort } from './note-sort.type';
import { NoteStateFilter } from './note-state-filter.type';

export interface NoteListFilter {
  readonly minImportance: number | null;
  readonly kind: NoteKind | null;
  readonly accountId: string | null;
  readonly hasDeadline: boolean | null;
  readonly olderThanDays: number | null;
  readonly receivedBefore: string | null;
  readonly search?: string;
  readonly state: NoteStateFilter;
  readonly sort: NoteSort;
  readonly page: number;
  readonly pageSize: number;
}
