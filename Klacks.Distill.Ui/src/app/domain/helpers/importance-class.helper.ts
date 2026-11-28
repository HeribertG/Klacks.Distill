// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The style class of an importance badge, one rule for every page that shows notes: high from HIGH_IMPORTANCE_FROM, middle
 * from MID_IMPORTANCE_FROM, low below.
 * @param importance - The importance of the note (1-5)
 */
import {
  HIGH_IMPORTANCE_FROM,
  IMPORTANCE_CLASS_HIGH,
  IMPORTANCE_CLASS_LOW,
  IMPORTANCE_CLASS_MID,
  MID_IMPORTANCE_FROM,
} from '../constants/importance.constants';

export function importanceClassOf(importance: number): string {
  if (importance >= HIGH_IMPORTANCE_FROM) return IMPORTANCE_CLASS_HIGH;
  return importance >= MID_IMPORTANCE_FROM ? IMPORTANCE_CLASS_MID : IMPORTANCE_CLASS_LOW;
}
