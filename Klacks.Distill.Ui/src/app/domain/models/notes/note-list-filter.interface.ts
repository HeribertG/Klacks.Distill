// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteKind } from './note-kind.type';
import { NoteSort } from './note-sort.type';
import { NoteStateTab } from './note-state-tab.type';

export interface NoteListFilter {
  readonly minImportance: number | null;
  readonly kind: NoteKind | null;
  readonly accountId: string | null;
  readonly hasDeadline: boolean | null;
  readonly olderThanDays: number | null;
  readonly receivedBefore: string | null;
  readonly search?: string;
  readonly state: NoteStateTab;
  readonly readOrMoved: boolean;
  readonly sort: NoteSort;
  readonly page: number;
  readonly pageSize: number;
  readonly focus?: string;
}
