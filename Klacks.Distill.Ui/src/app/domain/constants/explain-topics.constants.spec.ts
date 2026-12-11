// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { ExplainTopic } from '../models/assistant/explain-topic.type';
import { CORE_LANGUAGES } from './ui-languages.constants';
import { EXPLAIN_ASK_KEY, EXPLAIN_BUSY_KEY, EXPLAIN_TOPICS } from './explain-topics.constants';

const HERE = dirname(fileURLToPath(import.meta.url));
const I18N_FOLDER = resolve(HERE, '..', '..', '..', 'assets', 'i18n');
const QUESTION_PREFIX = 'assistant.explain.';
const NUGGET_NAME = /^[a-z]+(?:_[a-z]+)*$/;
const PLACEHOLDER = /\{\{/;

const catalogue = (language: string): Record<string, unknown> =>
  JSON.parse(readFileSync(join(I18N_FOLDER, `${language}.json`), 'utf8')) as Record<string, unknown>;
const topics = Object.keys(EXPLAIN_TOPICS) as ExplainTopic[];

describe('EXPLAIN_TOPICS', () => {
  it('gives every topic its own question key named after the topic', () => {
    for (const topic of topics) {
      expect(EXPLAIN_TOPICS[topic].questionKey).toBe(QUESTION_PREFIX + topic);
    }
  });

  it('names a knowledge nugget for every topic in lower snake case', () => {
    expect(topics.filter((topic) => !NUGGET_NAME.test(EXPLAIN_TOPICS[topic].knowledge))).toEqual([]);
  });

  it.each([...CORE_LANGUAGES])('has the question of every topic and both labels in %s, as a fixed sentence without a value', (language) => {
    const texts = catalogue(language);
    const keys = [EXPLAIN_ASK_KEY, EXPLAIN_BUSY_KEY, ...topics.map((topic) => EXPLAIN_TOPICS[topic].questionKey)];
    const problems = keys.filter((key) => {
      const text = texts[key];
      return typeof text !== 'string' || text.trim() === '' || PLACEHOLDER.test(text);
    });

    expect(problems).toEqual([]);
  });

  it('has no question in the language files that no topic asks', () => {
    const questions = Object.keys(catalogue('de')).filter((key) => key.startsWith(QUESTION_PREFIX));

    expect(questions.sort()).toEqual(topics.map((topic) => EXPLAIN_TOPICS[topic].questionKey).sort());
  });
});
