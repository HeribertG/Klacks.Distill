// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The part of a picture the crop dialog shows: how far it is zoomed in (1 = the short side fills the viewport) and the
 * centre of the visible square as a fraction of the picture (0 to 1, from the left and from the top).
 */
export interface CropView {
  readonly zoom: number;
  readonly centerX: number;
  readonly centerY: number;
}
