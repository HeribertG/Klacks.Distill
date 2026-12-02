// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether an answer gets the small "answered without looking anything up" mark: only when the server reported that no skill
 * ran in the turn (skillsUsed exactly 0; a missing count is unknown and never marks) and the answer holds a digit of any script,
 * because a number the assistant did not look up may be invented.
 * @param skillsUsed - How many skill calls ran in the turn, as the done event reported it; undefined when it was not reported
 * @param answer - The text of the answer as shown
 */
const ANY_DIGIT = /\p{Nd}/u;

export function answeredWithoutLookup(skillsUsed: number | undefined, answer: string): boolean {
  return skillsUsed === 0 && ANY_DIGIT.test(answer);
}
