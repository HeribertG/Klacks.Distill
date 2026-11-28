// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteListFilter } from './note-list-filter.interface';

export type NoteFilterSelection = Omit<NoteListFilter, 'page' | 'pageSize' | 'receivedBefore'>;

export type NoteFilterChange = Partial<Omit<NoteFilterSelection, 'search'>>;
