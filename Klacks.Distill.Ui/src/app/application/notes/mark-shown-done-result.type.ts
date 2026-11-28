// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type MarkShownDoneResult =
  | { readonly kind: 'marked'; readonly marked: number }
  | { readonly kind: 'changed'; readonly count: number | null }
  | { readonly kind: 'failed'; readonly status: number };
