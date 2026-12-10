// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A link or image found in an answer: only its text is kept, its address is dropped.
 * @param label - The text between the square brackets
 * @param end - The index right after the closing round bracket of the address
 */
export interface ChatMarkdownLinkMatch {
  readonly label: string;
  readonly end: number;
}
