// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The list of opened explanations kept in the browser: only the ids of the explanations (lower-case letters, digits and hyphens),
 * joined by commas, never a text. Anything else in the stored value is dropped when it is read.
 * @param stored - The stored list as read from the browser; null when there is none or the storage could not be read
 * @param ids - The ids of the explanations that are open
 */
import { ExpandedExplanationsValue } from '../models/preferences/expanded-explanations-value.type';

const EXPLANATION_ID = /^[a-z0-9]+(?:-[a-z0-9]+)*$/;
const SEPARATOR = ',';

export function isExplanationId(id: string): boolean {
  return EXPLANATION_ID.test(id);
}

export function expandedExplanationsOf(stored: string | null): ReadonlySet<string> {
  if (stored === null) return new Set();
  return new Set(stored.split(SEPARATOR).filter(isExplanationId));
}

export function toExpandedExplanationsValue(ids: Iterable<string>): ExpandedExplanationsValue {
  return [...ids].filter(isExplanationId).sort().join(SEPARATOR) as ExpandedExplanationsValue;
}
