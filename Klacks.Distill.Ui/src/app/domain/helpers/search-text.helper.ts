// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Brings a typed search text into the shape the API accepts: trimmed, every run of white space reduced to one space, at
 * most the first SEARCH_MAX_WORDS words and at most SEARCH_MAX_LENGTH characters (the API answers 400 for more). The
 * input field itself keeps what was typed; only the text that goes into the address and the request is normalised.
 * @param text - The search text as typed
 */
import { SEARCH_MAX_LENGTH, SEARCH_MAX_WORDS } from '../constants/search.constants';

const WHITE_SPACE = /\s+/;
const HIGH_SURROGATE_FIRST = 0xd800;
const HIGH_SURROGATE_LAST = 0xdbff;

export function normalizeSearchText(text: string): string {
  const words = text.split(WHITE_SPACE).filter((word) => word !== '');
  const cut = words.slice(0, SEARCH_MAX_WORDS).join(' ').slice(0, SEARCH_MAX_LENGTH);
  const last = cut.charCodeAt(cut.length - 1);
  const whole = last >= HIGH_SURROGATE_FIRST && last <= HIGH_SURROGATE_LAST ? cut.slice(0, -1) : cut;
  return whole.trim();
}
