// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows an answer of the assistant with its simple Markdown formatting: paragraphs, headings as bold lines, bulleted and
 * numbered lists, bold, italic, inline code and code blocks (parseChatMarkdown). Every piece of text goes into the page by
 * interpolation only, so HTML in an answer stays text and nothing becomes a link, an image or a script. While an answer streams
 * in, the blocks are read again on each piece and the elements are kept by position, so the text grows in place; a marker that is
 * not closed yet shows as text until its partner arrives. The template holds no white space between the elements, so the text
 * that is selected or copied is the answer without its markers.
 * @param text - The answer as the model wrote it
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { parseChatMarkdown } from '../../../domain/helpers/chat-markdown.helper';

@Component({
  selector: 'app-chat-markdown',
  imports: [NgTemplateOutlet],
  templateUrl: './chat-markdown.component.html',
  styleUrl: './chat-markdown.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChatMarkdownComponent {
  readonly text = input.required<string>();

  protected readonly blocks = computed(() => parseChatMarkdown(this.text()));
}
