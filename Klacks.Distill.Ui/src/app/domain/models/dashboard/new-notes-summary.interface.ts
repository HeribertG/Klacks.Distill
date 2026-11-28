// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteListItem } from '../notes/note-list-item.interface';

export interface NewNotesSummary {
  readonly count: number;
  readonly more: boolean;
  readonly top: readonly NoteListItem[];
}
