// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteState } from './note-state.type';

export type BulkDoneState = Extract<NoteState, 'Open' | 'SteppedBack'>;
