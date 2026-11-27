// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type SummaryPart =
  | { readonly kind: 'text'; readonly key: string; readonly params?: Readonly<Record<string, unknown>> }
  | { readonly kind: 'account'; readonly name: string | null };
