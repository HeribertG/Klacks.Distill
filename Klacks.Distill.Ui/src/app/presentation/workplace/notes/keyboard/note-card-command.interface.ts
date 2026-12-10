// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteKeyCommand } from '../../../../domain/models/notes/note-key-command.type';
import { NoteListItem } from '../../../../domain/models/notes/note-list-item.interface';

export interface NoteCardCommand {
  readonly note: NoteListItem;
  readonly command: NoteKeyCommand;
}
