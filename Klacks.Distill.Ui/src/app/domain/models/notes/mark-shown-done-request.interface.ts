// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteSelectionBody } from './note-selection-body.interface';

export interface MarkShownDoneRequest {
  readonly filter: NoteSelectionBody;
  readonly count: number;
  readonly listedAtUtc: string;
  readonly digest: string;
}
