// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the small Markdown subset of an assistant answer into blocks of plain text runs, so the page can show it without ever
 * treating a character as markup. Blocks: paragraphs (cut at blank lines; a single line break stays in the text), headings (#
 * to ###### and a space; shown as a bold line), bulleted lists (-, * or + and a space), numbered lists (digits, . or ) and a
 * space; the first number is kept), code blocks between ``` fences (an open fence runs to the end, so a streamed block is code
 * at once). Indented items of the same kind are flattened into their list (a nested list of the other kind starts a block of
 * its own), an indented line without marker continues the last item, a blank line between two items of the same list keeps the
 * list. Horizontal rules are dropped, quote markers (>) are removed. Inline: **bold**, *italic* (not right after or before
 * another *), ***bold italic***, `code`; a marker without its closing partner, an empty pair and a pair with white space on its
 * inner side stay text, and no marker reaches over a blank line. A link [text](address) and an image
 * ![alt](address) give only their text (round brackets inside the address are matched, an address has no white space and at most
 * MAX_ADDRESS_LENGTH characters): the address is dropped, so nothing in an answer can become a link or load anything. HTML and
 * every other character stay literal text. Every search for a closing marker stops at the next candidate or after a bounded
 * length, so the scan stays close to linear even for text full of unclosed markers.
 * @param text - The answer as the model wrote it, possibly still streaming
 */
import { ChatMarkdownBlock } from '../models/assistant/chat-markdown-block.interface';
import { ChatMarkdownBlockKind } from '../models/assistant/chat-markdown-block-kind.type';
import { ChatMarkdownLinkMatch } from '../models/assistant/chat-markdown-link-match.interface';
import { ChatMarkdownOpenBlock } from '../models/assistant/chat-markdown-open-block.interface';
import { ChatMarkdownRun } from '../models/assistant/chat-markdown-run.interface';

type RunStyle = Omit<ChatMarkdownRun, 'text'>;

const FIRST_NUMBER = 1;
const STAR = '*';
const BACKTICK = '`';
const OPEN_BRACKET = '[';
const CLOSE_BRACKET = ']';
const OPEN_PAREN = '(';
const CLOSE_PAREN = ')';
const BANG = '!';
const LINE_BREAK = '\n';
const BOLD_MARKER = '**';
const BOLD_ITALIC_MARKER = '***';
const MAX_ADDRESS_LENGTH = 2048;
const LABEL_TO_ADDRESS = '](';
const PLAIN: RunStyle = { bold: false, italic: false, code: false };
const CARRIAGE_RETURN = /\r\n?/g;
const FENCE = /^\s*```/;
const HORIZONTAL_RULE = /^\s*(?:(?:-\s*){3,}|(?:\*\s*){3,}|(?:_\s*){3,})$/;
const HEADING = /^\s{0,3}#{1,6}\s+(.*)$/;
const BULLET = /^\s*[-*+]\s+(.*)$/;
const NUMBERED = /^\s*(\d{1,9})[.)]\s+(.*)$/;
const QUOTE = /^\s*>\s?(.*)$/;
const INDENTED = /^\s+\S/;
const WHITE_SPACE = /\s/;

const isSpace = (value: string | undefined): boolean => value === undefined || WHITE_SPACE.test(value);

const pushRun = (runs: ChatMarkdownRun[], text: string, style: RunStyle): void => {
  if (text === '') return;
  const last = runs.at(-1);
  if (last && last.bold === style.bold && last.italic === style.italic && last.code === style.code) {
    runs[runs.length - 1] = { ...last, text: last.text + text };
    return;
  }
  runs.push({ text, ...style });
};

const pairEnd = (text: string, from: number, marker: string): number => {
  const end = text.indexOf(marker, from);
  if (end <= from || isSpace(text[from]) || isSpace(text[end - 1])) return -1;
  return end;
};

const italicEnd = (text: string, from: number): number => {
  if (isSpace(text[from])) return -1;
  let index = from;
  while (index < text.length) {
    if (text[index] !== STAR) {
      index++;
      continue;
    }
    if (text[index + 1] === STAR) {
      index += BOLD_MARKER.length;
      continue;
    }
    return index > from && !isSpace(text[index - 1]) && text[index - 1] !== STAR ? index : -1;
  }
  return -1;
};

const linkAt = (text: string, open: number): ChatMarkdownLinkMatch | null => {
  let index = open + 1;
  while (index < text.length && text[index] !== CLOSE_BRACKET) {
    if (text[index] === OPEN_BRACKET || text[index] === LINE_BREAK) return null;
    index++;
  }
  if (index === open + 1 || text[index] !== CLOSE_BRACKET || text[index + 1] !== OPEN_PAREN) return null;
  const label = text.slice(open + 1, index);
  index += LABEL_TO_ADDRESS.length;
  const addressStart = index;
  let depth = 0;
  while (index < text.length && (text[index] !== CLOSE_PAREN || depth > 0)) {
    if (isSpace(text[index]) || index - addressStart > MAX_ADDRESS_LENGTH) return null;
    if (text[index] === OPEN_PAREN) depth++;
    if (text[index] === CLOSE_PAREN) depth--;
    index++;
  }
  if (index === addressStart || text[index] !== CLOSE_PAREN) return null;
  return { label, end: index + 1 };
};

const parseInline = (text: string, style: RunStyle, inLink: boolean, runs: ChatMarkdownRun[]): void => {
  let plain = '';
  let index = 0;
  const flush = (): void => {
    pushRun(runs, plain, style);
    plain = '';
  };
  while (index < text.length) {
    const char = text[index];
    if (char === BACKTICK) {
      const end = text.indexOf(BACKTICK, index + 1);
      if (end > index + 1) {
        flush();
        pushRun(runs, text.slice(index + 1, end), { ...style, code: true });
        index = end + 1;
        continue;
      }
    }
    if (text.startsWith(BOLD_ITALIC_MARKER, index) && !style.bold && !style.italic) {
      const end = pairEnd(text, index + BOLD_ITALIC_MARKER.length, BOLD_ITALIC_MARKER);
      if (end > 0) {
        flush();
        parseInline(text.slice(index + BOLD_ITALIC_MARKER.length, end), { ...style, bold: true, italic: true }, inLink, runs);
        index = end + BOLD_ITALIC_MARKER.length;
        continue;
      }
    }
    if (char === STAR && text[index + 1] === STAR && !style.bold) {
      const end = pairEnd(text, index + BOLD_MARKER.length, BOLD_MARKER);
      if (end > 0) {
        flush();
        parseInline(text.slice(index + BOLD_MARKER.length, end), { ...style, bold: true }, inLink, runs);
        index = end + BOLD_MARKER.length;
        continue;
      }
    }
    if (char === STAR && text[index + 1] !== STAR && text[index - 1] !== STAR && !style.italic) {
      const end = italicEnd(text, index + 1);
      if (end > 0) {
        flush();
        parseInline(text.slice(index + 1, end), { ...style, italic: true }, inLink, runs);
        index = end + 1;
        continue;
      }
    }
    const image = char === BANG && text[index + 1] === OPEN_BRACKET;
    if (!inLink && (char === OPEN_BRACKET || image)) {
      const link = linkAt(text, image ? index + 1 : index);
      if (link) {
        flush();
        parseInline(link.label, style, true, runs);
        index = link.end;
        continue;
      }
    }
    plain += char;
    index++;
  }
  flush();
};

const runsOf = (text: string): ChatMarkdownRun[] => {
  const runs: ChatMarkdownRun[] = [];
  parseInline(text, PLAIN, false, runs);
  return runs;
};

const toBlock = (open: ChatMarkdownOpenBlock): ChatMarkdownBlock | null => {
  if (open.kind === 'code') {
    const text = open.items[0];
    return text.trim() === '' ? null : { kind: 'code', items: [[{ text, ...PLAIN, code: true }]], start: FIRST_NUMBER };
  }
  const items = open.items.map((item) => runsOf(item.trim())).filter((runs) => runs.length > 0);
  return items.length === 0 ? null : { kind: open.kind, items, start: open.start };
};

class BlockReader {
  readonly blocks: ChatMarkdownBlock[] = [];
  private open: ChatMarkdownOpenBlock | null = null;
  private afterBlank = false;
  private codeLines: string[] | null = null;

  read(line: string): void {
    if (this.codeLines) {
      if (FENCE.test(line)) this.closeCode();
      else this.codeLines.push(line);
      return;
    }
    if (FENCE.test(line)) {
      this.close();
      this.codeLines = [];
      return;
    }
    if (line.trim() === '') {
      if (!this.inList()) this.close();
      this.afterBlank = true;
      return;
    }
    this.readContent(line);
    this.afterBlank = false;
  }

  finish(): ChatMarkdownBlock[] {
    if (this.codeLines) this.closeCode();
    this.close();
    return this.blocks;
  }

  private readContent(line: string): void {
    const bullet = line.match(BULLET);
    const numbered = line.match(NUMBERED);
    if (HORIZONTAL_RULE.test(line)) {
      this.close();
      return;
    }
    if (bullet) {
      this.addItem('bullets', bullet[1], FIRST_NUMBER);
      return;
    }
    if (numbered) {
      this.addItem('numbers', numbered[2], Number(numbered[1]));
      return;
    }
    const list = this.inList() ? this.open : null;
    if (list && !this.afterBlank && INDENTED.test(line)) {
      list.items[list.items.length - 1] += LINE_BREAK + line.trim();
      return;
    }
    if (list) this.close();
    const heading = line.match(HEADING);
    if (heading) {
      this.close();
      this.pushBlock({ kind: 'heading', items: [heading[1]], start: FIRST_NUMBER });
      return;
    }
    const content = (line.match(QUOTE)?.[1] ?? line).trim();
    if (this.open?.kind === 'paragraph') {
      this.open.items[0] += LINE_BREAK + content;
      return;
    }
    this.close();
    this.open = { kind: 'paragraph', items: [content], start: FIRST_NUMBER };
  }

  private addItem(kind: ChatMarkdownBlockKind, item: string, start: number): void {
    if (this.open?.kind === kind) {
      this.open.items.push(item);
      return;
    }
    this.close();
    this.open = { kind, items: [item], start };
  }

  private inList(): boolean {
    return this.open?.kind === 'bullets' || this.open?.kind === 'numbers';
  }

  private closeCode(): void {
    this.pushBlock({ kind: 'code', items: [(this.codeLines ?? []).join(LINE_BREAK)], start: FIRST_NUMBER });
    this.codeLines = null;
  }

  private close(): void {
    if (this.open) this.pushBlock(this.open);
    this.open = null;
  }

  private pushBlock(open: ChatMarkdownOpenBlock): void {
    const block = toBlock(open);
    if (block) this.blocks.push(block);
  }
}

export function parseChatMarkdown(text: string): ChatMarkdownBlock[] {
  const reader = new BlockReader();
  for (const line of text.replace(CARRIAGE_RETURN, LINE_BREAK).split(LINE_BREAK)) reader.read(line);
  return reader.finish();
}
