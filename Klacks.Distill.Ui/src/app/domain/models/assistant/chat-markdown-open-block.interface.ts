// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A block of an answer while its lines are still being read: the raw text of each item before the inline markers are read.
 * @param kind - What the block is
 * @param items - The raw text of each item; a paragraph, a heading and a code block have exactly one
 * @param start - The number of the first item of a numbered list; 1 for every other block
 */
import { ChatMarkdownBlockKind } from './chat-markdown-block-kind.type';

export interface ChatMarkdownOpenBlock {
  readonly kind: ChatMarkdownBlockKind;
  readonly items: string[];
  readonly start: number;
}
