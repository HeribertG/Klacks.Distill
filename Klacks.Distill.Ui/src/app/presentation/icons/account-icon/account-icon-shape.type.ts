// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type AccountIconShape =
  | { readonly path: string; readonly pale?: boolean; readonly evenOdd?: boolean }
  | { readonly cx: number; readonly cy: number; readonly r: number; readonly pale?: boolean };
