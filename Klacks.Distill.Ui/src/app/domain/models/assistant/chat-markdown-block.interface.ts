// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One block of an answer: a paragraph, a heading (shown as a bold line), a bulleted or numbered list, or a code block.
 * @param kind - What the block is
 * @param items - The runs of each item of a list; a paragraph, a heading and a code block have exactly one item
 * @param start - The number of the first item of a numbered list; 1 for every other block
 */
import { ChatMarkdownBlockKind } from './chat-markdown-block-kind.type';
import { ChatMarkdownRun } from './chat-markdown-run.interface';

export interface ChatMarkdownBlock {
  readonly kind: ChatMarkdownBlockKind;
  readonly items: readonly (readonly ChatMarkdownRun[])[];
  readonly start: number;
}
