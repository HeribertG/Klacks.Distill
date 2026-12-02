// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Cuts a streamed answer into pieces that are spoken one after the other. A piece ends after a sentence end (. ! ? \u2026 or a
 * line break) that is followed by white space, as soon as the piece has at least MIN_SENTENCE_CHARS characters (so "Dr. Meier"
 * stays together); a piece that reaches MAX_SENTENCE_CHARS without a sentence end is cut at its last space (at the limit when
 * there is none, never inside a surrogate pair). The pieces are contiguous slices of the buffer, a closing quote or bracket
 * and the white space after the end belong to the piece it closes; a sentence end right after a pseudonym token prefix
 * (PSEUDONYM_TOKEN_PREFIXES, up to three separators between) is no cut when digits follow, and the piece waits when the buffer
 * ends there, so the two halves of a token are never spoken apart; with final = false the unfinished part stays in rest, with
 * final = true it is a piece of its own. A piece of white space only is never returned.
 * @param buffer - All text of the answer that was not yet handed out
 * @param final - The answer is complete: the rest is a piece too
 */
import {
  AssistantSpeech,
  PSEUDONYM_TOKEN_PREFIXES,
  SENTENCE_CLOSING_CHARACTERS,
  SENTENCE_END_CHARACTERS,
} from '../constants/assistant-speech.constants';
import { SentenceSplit } from '../models/speech/sentence-split.interface';

const HIGH_SURROGATE_FIRST = 0xd800;
const HIGH_SURROGATE_LAST = 0xdbff;
const SURROGATE_PAIR_LENGTH = 2;
const NEW_LINE = '\n';
const WHITE_SPACE = /\s/;
const DIGIT = /\d/;
const ENDS_WITH_TOKEN_PREFIX = new RegExp(`(?:^|[^\\p{L}\\p{N}])(?:${PSEUDONYM_TOKEN_PREFIXES.join('|')})[^\\p{L}\\p{N}]{0,3}$`, 'iu');

const isHighSurrogate = (value: string, index: number): boolean => {
  const code = value.charCodeAt(index);
  return code >= HIGH_SURROGATE_FIRST && code <= HIGH_SURROGATE_LAST;
};

const isBlank = (value: string): boolean => value.trim() === '';

const endOfSentence = (buffer: string, start: number): number => {
  const last = Math.min(buffer.length, start + AssistantSpeech.MAX_SENTENCE_CHARS);
  for (let index = start; index < last; index++) {
    if (!SENTENCE_END_CHARACTERS.includes(buffer[index])) continue;
    let end = index + 1;
    while (end < buffer.length && SENTENCE_CLOSING_CHARACTERS.includes(buffer[end])) end++;
    if (end - start < AssistantSpeech.MIN_SENTENCE_CHARS) continue;
    if (end >= buffer.length || end - start > AssistantSpeech.MAX_SENTENCE_CHARS) return -1;
    if (buffer[index] !== NEW_LINE && !WHITE_SPACE.test(buffer[end])) continue;
    while (end < buffer.length && WHITE_SPACE.test(buffer[end])) end++;
    if (ENDS_WITH_TOKEN_PREFIX.test(buffer.slice(start, index))) {
      if (end >= buffer.length) return -1;
      if (DIGIT.test(buffer[end])) continue;
    }
    return end;
  }
  return -1;
};

const forcedCut = (buffer: string, start: number): number => {
  const limit = start + AssistantSpeech.MAX_SENTENCE_CHARS;
  const space = buffer.lastIndexOf(' ', limit - 1);
  let cut = space > start ? space + 1 : limit;
  if (cut === limit && isHighSurrogate(buffer, cut - 1)) cut--;
  return cut > start ? cut : start + SURROGATE_PAIR_LENGTH;
};

export function splitSentences(buffer: string, final: boolean): SentenceSplit {
  const sentences: string[] = [];
  let start = 0;
  while (start < buffer.length) {
    let end = endOfSentence(buffer, start);
    if (end < 0 && buffer.length - start >= AssistantSpeech.MAX_SENTENCE_CHARS) end = forcedCut(buffer, start);
    if (end < 0) break;
    const piece = buffer.slice(start, end);
    if (!isBlank(piece)) sentences.push(piece);
    start = end;
  }
  const rest = buffer.slice(start);
  if (!final) return { sentences, rest };
  if (!isBlank(rest)) sentences.push(rest);
  return { sentences, rest: '' };
}
