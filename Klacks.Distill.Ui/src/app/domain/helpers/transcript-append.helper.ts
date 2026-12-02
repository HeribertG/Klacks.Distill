// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Puts a recognised text behind what the owner has already typed: one space between the two (none when the field is empty or
 * the transcript is), cut to the longest question the API accepts, never inside a surrogate pair.
 * @param current - What the field holds now
 * @param transcript - The recognised text
 * @param maxChars - The most characters the field may hold
 */
const HIGH_SURROGATE_FIRST = 0xd800;
const HIGH_SURROGATE_LAST = 0xdbff;

export function appendTranscript(current: string, transcript: string, maxChars: number): string {
  const spoken = transcript.trim();
  if (spoken === '') return current;
  const head = current.trim() === '' ? '' : `${current.trimEnd()} `;
  const joined = head + spoken;
  if (joined.length <= maxChars) return joined;
  const code = joined.charCodeAt(maxChars - 1);
  return joined.slice(0, code >= HIGH_SURROGATE_FIRST && code <= HIGH_SURROGATE_LAST ? maxChars - 1 : maxChars);
}
