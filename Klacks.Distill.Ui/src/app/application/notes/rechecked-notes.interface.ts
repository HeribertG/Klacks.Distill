// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';

export interface RecheckedNotes {
  readonly page: PagedList<NoteListItem> | null;
  readonly notes: ReadonlyMap<string, NoteListItem>;
}
