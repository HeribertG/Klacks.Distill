// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteStateFilter } from './note-state-filter.type';

export type NoteStateTab = Exclude<NoteStateFilter, 'SteppedBack'>;
