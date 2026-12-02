// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AssistantSpeech } from '../constants/assistant-speech.constants';
import { splitSentences } from './speech-sentence-splitter.helper';

const MAX = AssistantSpeech.MAX_SENTENCE_CHARS;

describe('splitSentences', () => {
  it('holds a short piece back until a sentence end with white space after it has the minimum length', () => {
    expect(splitSentences('Hallo Welt.', false)).toEqual({ sentences: [], rest: 'Hallo Welt.' });
    expect(splitSentences('Hallo Welt. Das ist gut. Und', false)).toEqual({ sentences: ['Hallo Welt. Das ist gut. '], rest: 'Und' });
  });

  it('never cuts a pseudonym token prefix from the digits that follow it', () => {
    const lead = 'Bitte schreibe heute noch an ';
    expect(splitSentences(`${lead}NAME\n0001 und frage nach. Dann`, false)).toEqual({
      sentences: [`${lead}NAME\n0001 und frage nach. `],
      rest: 'Dann',
    });
    expect(splitSentences(`${lead}NAME. 0001 und frage nach. Dann`, false)).toEqual({
      sentences: [`${lead}NAME. 0001 und frage nach. `],
      rest: 'Dann',
    });
    expect(splitSentences(`${lead}name.\n0001 und frage nach. Dann`, false).sentences).toEqual([`${lead}name.\n0001 und frage nach. `]);
    expect(splitSentences(`${lead}IBAN.. 0001 und frage nach. Dann`, false).sentences).toEqual([`${lead}IBAN.. 0001 und frage nach. `]);
  });

  it('waits for the next text when a token prefix ends the buffer, and cuts when no digits follow', () => {
    const lead = 'Bitte schreibe heute noch an ';
    expect(splitSentences(`${lead}NAME\n`, false)).toEqual({ sentences: [], rest: `${lead}NAME\n` });
    expect(splitSentences(`${lead}NAME. `, false)).toEqual({ sentences: [], rest: `${lead}NAME. ` });
    expect(splitSentences(`${lead}NAME\n`, true)).toEqual({ sentences: [`${lead}NAME\n`], rest: '' });
    expect(splitSentences(`${lead}NAME\nDann geht es weiter`, false)).toEqual({
      sentences: [`${lead}NAME\n`],
      rest: 'Dann geht es weiter',
    });
    expect(splitSentences(`${lead}Mail. Dann`, false).sentences).toEqual([`${lead}Mail. `]);
  });

  it('gives the same pieces for a split token when the text arrives in chunks', () => {
    const whole = 'Bitte schreibe heute noch an NAME\n0001 und frage nach. Dann';
    let buffer = '';
    const got: string[] = [];
    for (const chunk of ['Bitte schreibe heute noch an NAME', '\n', '00', '01 und frage nach. ', 'Dann']) {
      buffer += chunk;
      const split = splitSentences(buffer, false);
      got.push(...split.sentences);
      buffer = split.rest;
    }
    expect(got).toEqual(['Bitte schreibe heute noch an NAME\n0001 und frage nach. ']);
    expect(buffer).toBe('Dann');
    expect(splitSentences(whole, false).sentences).toEqual(got);
  });

  it('keeps an abbreviation below the minimum joined with its sentence', () => {
    expect(splitSentences('Dr. Meier kommt morgen um acht Uhr. Dann', false)).toEqual({
      sentences: ['Dr. Meier kommt morgen um acht Uhr. '],
      rest: 'Dann',
    });
  });

  it('gives the same pieces when the text arrives in chunks', () => {
    const whole = 'Das ist der erste Satz. Das ist der zweite Satz! Und ein dritter Satz? Rest';
    const expected = splitSentences(whole, false);
    let buffer = '';
    const got: string[] = [];
    for (const chunk of ['Das ist der er', 'ste Satz', '. Das ist der zweite Sa', 'tz! Und ein dritter Satz', '? Rest']) {
      buffer += chunk;
      const split = splitSentences(buffer, false);
      got.push(...split.sentences);
      buffer = split.rest;
    }
    expect(got).toEqual(expected.sentences);
    expect(buffer).toBe(expected.rest);
  });

  it('does not end a sentence at a dot inside a number or without white space after it', () => {
    expect(splitSentences('Der Wert ist 3.5 Prozent und mehr als das.Ende', false)).toEqual({
      sentences: [],
      rest: 'Der Wert ist 3.5 Prozent und mehr als das.Ende',
    });
  });

  it('ends a piece at a line break, at an ellipsis and after a closing quote', () => {
    expect(splitSentences('Eine Zeile mit genug Zeichen\nZweite', false)).toEqual({ sentences: ['Eine Zeile mit genug Zeichen\n'], rest: 'Zweite' });
    expect(splitSentences('Das dauert wirklich sehr lange… Dann', false).sentences).toEqual(['Das dauert wirklich sehr lange… ']);
    expect(splitSentences('Er sagte: "Das ist ein langer Satz." Danach', false).sentences).toEqual(['Er sagte: "Das ist ein langer Satz." ']);
  });

  it('cuts a piece without a sentence end at the last space before the limit', () => {
    const words = Array.from({ length: 120 }, () => 'wort').join(' ');
    const split = splitSentences(words, false);

    expect(split.sentences).toHaveLength(1);
    expect(split.sentences[0].length).toBeLessThanOrEqual(MAX);
    expect(split.sentences[0].endsWith(' ')).toBe(true);
    expect(split.sentences[0] + split.rest).toBe(words);
  });

  it('cuts at the limit when there is no space, and never inside a surrogate pair', () => {
    const plain = splitSentences('x'.repeat(MAX + 10), false);
    expect(plain.sentences).toEqual(['x'.repeat(MAX)]);
    const emoji = splitSentences('x'.repeat(MAX - 1) + '\u{1F600}'.repeat(5), false);
    expect(emoji.sentences[0]).toBe('x'.repeat(MAX - 1));
    expect(emoji.sentences[0] + emoji.rest).toBe('x'.repeat(MAX - 1) + '\u{1F600}'.repeat(5));
  });

  it('flushes the rest as a piece when the answer is final, and drops white space only', () => {
    expect(splitSentences('Kurz', true)).toEqual({ sentences: ['Kurz'], rest: '' });
    expect(splitSentences('Das ist ein ganzer Satz hier.   ', true)).toEqual({ sentences: ['Das ist ein ganzer Satz hier.   '], rest: '' });
    expect(splitSentences('  \n ', true)).toEqual({ sentences: [], rest: '' });
    expect(splitSentences('', true)).toEqual({ sentences: [], rest: '' });
  });

  it('is contiguous for any input: the pieces and the rest give the buffer back, and no piece is too long', () => {
    const alphabet = ['a', 'b', ' ', '. ', '!', '?', '\n', '…', '\u{1F600}', 'wort ', 'Dr. '];
    let seed = 7;
    const next = (): number => {
      seed = (seed * 1103515245 + 12345) % 2147483648;
      return seed;
    };
    for (let round = 0; round < 200; round++) {
      let text = '';
      const parts = (next() % 400) + 1;
      for (let index = 0; index < parts; index++) text += alphabet[next() % alphabet.length];
      const split = splitSentences(text, false);
      expect(split.sentences.join('') + split.rest).toBe(text);
      for (const sentence of split.sentences) expect(sentence.length).toBeLessThanOrEqual(MAX + 8);
    }
  });
});
