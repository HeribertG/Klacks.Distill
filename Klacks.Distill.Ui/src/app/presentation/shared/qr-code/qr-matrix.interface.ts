// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The drawable form of a QR code: its width in modules (the quiet zone included) and the dark modules only.
 * @param size - Width and height in modules
 * @param dark - Column (x) and row (y) of every dark module
 */
export interface QrMatrix {
  readonly size: number;
  readonly dark: readonly { readonly x: number; readonly y: number }[];
}
