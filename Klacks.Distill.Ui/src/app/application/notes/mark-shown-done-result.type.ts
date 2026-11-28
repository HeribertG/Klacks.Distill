// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BulkDoneTarget } from '../../domain/models/notes/bulk-done-target.interface';

export type MarkShownDoneResult =
  | { readonly kind: 'marked'; readonly marked: number }
  | { readonly kind: 'changed'; readonly target: BulkDoneTarget | null }
  | { readonly kind: 'failed'; readonly status: number };
