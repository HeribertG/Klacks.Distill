// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BulkDoneState } from './bulk-done-state.type';
import { NoteKind } from './note-kind.type';

export interface NoteSelectionBody {
  readonly minImportance: number | null;
  readonly kind: NoteKind | null;
  readonly accountId: string | null;
  readonly hasDeadline: boolean | null;
  readonly search: string | null;
  readonly receivedBefore: string | null;
  readonly state: BulkDoneState;
}
