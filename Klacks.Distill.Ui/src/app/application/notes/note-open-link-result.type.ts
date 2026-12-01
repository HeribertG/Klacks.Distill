// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type NoteOpenLinkResult =
  | { readonly kind: 'resolved'; readonly url: string }
  | { readonly kind: 'failed'; readonly messageKey: string | null; readonly messageParams?: Readonly<Record<string, number>> };
