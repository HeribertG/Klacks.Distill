// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteKeyCommand } from './note-key-command.type';

export type NoteStateKeyCommand = Exclude<NoteKeyCommand, 'open'>;
