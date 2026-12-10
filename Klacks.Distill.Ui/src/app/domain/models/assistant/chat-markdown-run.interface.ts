// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One piece of text of an answer with the same look: plain text that the page only ever shows by interpolation.
 * @param text - The text, never markup
 * @param bold - Between ** and **
 * @param italic - Between * and *
 * @param code - Between backticks, or a line of a code block
 */
export interface ChatMarkdownRun {
  readonly text: string;
  readonly bold: boolean;
  readonly italic: boolean;
  readonly code: boolean;
}
