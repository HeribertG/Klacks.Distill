// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join, resolve } from 'path';
import { fileURLToPath } from 'url';
import { factsOf, startGreetingOf } from '../../testing/start-greeting.testing';
import { CORE_LANGUAGES } from '../constants/ui-languages.constants';
import {
  GREETING_FACT_KEYS,
  GREETING_FIRST_STEP_KEYS,
  GREETING_NOTHING_URGENT_KEY,
  GREETING_OPENING_KEYS,
  GREETING_SHORT_KEY,
  GREETING_WELCOME_KEY,
} from '../constants/start-greeting.constants';
import { greetingPartsOf, nextGreetingVariant } from './start-greeting-template.helper';

const I18N_FOLDER = join(resolve(dirname(fileURLToPath(import.meta.url)), '..', '..', '..'), 'assets', 'i18n');
const catalogue = (language: string): Record<string, string> => JSON.parse(readFileSync(join(I18N_FOLDER, `${language}.json`), 'utf8')) as Record<string, string>;
const keysOf = (answer = startGreetingOf(), variant: '0' | '1' | '2' = '0'): string[] => greetingPartsOf(answer, variant).map((part) => part.key);

describe('greetingPartsOf', () => {
  it('is the one line "welcome back" for a short greeting, whatever the facts', () => {
    const answer = startGreetingOf({ kind: 'Short', facts: factsOf({ dueToday: 4 }) });

    expect(greetingPartsOf(answer, '2')).toEqual([{ key: GREETING_SHORT_KEY, count: 0 }]);
  });

  it('opens with the variant of the day part and says "nothing urgent" when no fact is not zero', () => {
    expect(keysOf(startGreetingOf({ daypart: 'Morning' }), '0')).toEqual([GREETING_OPENING_KEYS.Morning[0], GREETING_NOTHING_URGENT_KEY]);
    expect(keysOf(startGreetingOf({ daypart: 'Afternoon' }), '1')).toEqual([GREETING_OPENING_KEYS.Afternoon[1], GREETING_NOTHING_URGENT_KEY]);
    expect(keysOf(startGreetingOf({ daypart: 'Evening' }), '2')).toEqual([GREETING_OPENING_KEYS.Evening[2], GREETING_NOTHING_URGENT_KEY]);
  });

  it('does not mention the open notes alone, so a quiet day is still "nothing urgent"', () => {
    expect(keysOf(startGreetingOf({ facts: factsOf({ openNotes: 12 }) }))).toEqual([GREETING_OPENING_KEYS.Morning[0], GREETING_NOTHING_URGENT_KEY]);
  });

  it('uses the key for one and the key for several by the count, and passes the count', () => {
    const one = greetingPartsOf(startGreetingOf({ facts: factsOf({ newNotes: 1 }) }), '0');
    const several = greetingPartsOf(startGreetingOf({ facts: factsOf({ newNotes: 3 }) }), '0');

    expect(one[1]).toEqual({ key: GREETING_FACT_KEYS.NEW_ONE, count: 1 });
    expect(several[1]).toEqual({ key: GREETING_FACT_KEYS.NEW_OTHER, count: 3 });
  });

  it('names at most the two heaviest facts, in the order lost sign-in, unreadable account, overdue, due today, urgent, due tomorrow, new', () => {
    const everything = factsOf({ newNotes: 5, dueToday: 2, dueTomorrow: 1, overdue: 3, urgent: 4, failingAccounts: 2, signInLost: true });

    expect(keysOf(startGreetingOf({ facts: everything })).slice(1)).toEqual([GREETING_FACT_KEYS.SIGN_IN_LOST, GREETING_FACT_KEYS.FAILING_OTHER]);
    expect(keysOf(startGreetingOf({ facts: { ...everything, signInLost: false, failingAccounts: 0 } })).slice(1)).toEqual([
      GREETING_FACT_KEYS.OVERDUE_OTHER,
      GREETING_FACT_KEYS.DUE_TODAY_OTHER,
    ]);
    expect(keysOf(startGreetingOf({ facts: factsOf({ urgent: 1, dueTomorrow: 2, newNotes: 9 }) })).slice(1)).toEqual([
      GREETING_FACT_KEYS.URGENT_ONE,
      GREETING_FACT_KEYS.DUE_TOMORROW_OTHER,
    ]);
  });

  it('skips a fact that is zero and takes the next one', () => {
    expect(keysOf(startGreetingOf({ facts: factsOf({ dueToday: 0, newNotes: 2 }) })).slice(1)).toEqual([GREETING_FACT_KEYS.NEW_OTHER]);
  });

  it('says a lost sign-in once, with one key', () => {
    expect(keysOf(startGreetingOf({ facts: factsOf({ signInLost: true }) })).slice(1)).toEqual([GREETING_FACT_KEYS.SIGN_IN_LOST]);
  });

  it('welcomes a fresh installation with its first step instead of the day part and the facts', () => {
    expect(keysOf(startGreetingOf({ facts: factsOf({ firstStep: 'ConnectAi', newNotes: 2 }) }))).toEqual([
      GREETING_WELCOME_KEY,
      GREETING_FIRST_STEP_KEYS.ConnectAi,
    ]);
    expect(keysOf(startGreetingOf({ facts: factsOf({ firstStep: 'ConnectSource' }) }))).toEqual([
      GREETING_WELCOME_KEY,
      GREETING_FIRST_STEP_KEYS.ConnectSource,
    ]);
  });

  it('greets as usual with the facts for the reminder of the channel guide, which is no welcome and no part of the sentence', () => {
    expect(keysOf(startGreetingOf({ facts: factsOf({ firstStep: 'ContinueChannelSetup', newNotes: 2 }) }))).toEqual([
      GREETING_OPENING_KEYS.Morning[0],
      GREETING_FACT_KEYS.NEW_OTHER,
    ]);
    expect(keysOf(startGreetingOf({ facts: factsOf({ firstStep: 'ContinueChannelSetup' }) }))).toEqual([
      GREETING_OPENING_KEYS.Morning[0],
      GREETING_NOTHING_URGENT_KEY,
    ]);
  });

  it('greets as usual when the first step is None or missing (an older API), and a short greeting stays short', () => {
    expect(keysOf(startGreetingOf({ facts: factsOf({ firstStep: 'None' }) }))).toEqual([GREETING_OPENING_KEYS.Morning[0], GREETING_NOTHING_URGENT_KEY]);
    expect(keysOf(startGreetingOf({ kind: 'Short', facts: factsOf({ firstStep: 'ConnectAi' }) }))).toEqual([GREETING_SHORT_KEY]);
  });
});

describe('nextGreetingVariant', () => {
  it.each([
    [null, '0'],
    ['0', '1'],
    ['1', '2'],
    ['2', '0'],
    ['garbage', '0'],
  ])('follows %j with %s, never the same twice', (last, next) => {
    expect(nextGreetingVariant(last)).toBe(next);
  });
});

describe('texts of the start greeting', () => {
  const allKeys = [
    GREETING_SHORT_KEY,
    GREETING_NOTHING_URGENT_KEY,
    GREETING_WELCOME_KEY,
    ...Object.values(GREETING_FIRST_STEP_KEYS),
    ...Object.values(GREETING_OPENING_KEYS).flat(),
    ...Object.values(GREETING_FACT_KEYS),
  ];
  const FORMAL_GERMAN = /\b(?:Sie|Ihnen|Ihr|Ihre)\b/;
  const FAMILIAR_FRENCH = /\b(?:tu|te|toi|ton|ta|tes)\b/i;
  const FORMAL_FRENCH_SIGNAL = /\bvous\b|\bvotre\b|\bvos\b/i;

  it.each(CORE_LANGUAGES)('has every text of the greeting in %s, and the count in each text of a number', (language) => {
    const texts = catalogue(language);
    const missing = allKeys.filter((key) => (texts[key] ?? '').trim() === '');
    const noCount = [...Object.values(GREETING_FACT_KEYS)]
      .filter((key) => /\.(?:one|other)$/.test(key) && key !== GREETING_FACT_KEYS.FAILING_ONE)
      .filter((key) => !texts[key].includes('{{count}}'));

    expect(missing).toEqual([]);
    expect(noCount).toEqual([]);
  });

  it('writes German with du, French with vous and Italian without a formal address', () => {
    const texts = (language: string): string[] => allKeys.map((key) => catalogue(language)[key]);

    expect(texts('de').filter((text) => FORMAL_GERMAN.test(text) || text.includes('ß'))).toEqual([]);
    expect(texts('fr').filter((text) => FAMILIAR_FRENCH.test(text))).toEqual([]);
    expect(texts('fr').filter((text) => FORMAL_FRENCH_SIGNAL.test(text)).length).toBeGreaterThan(0);
    expect(texts('it').filter((text) => /\bLei\b|\bLa sua\b/.test(text))).toEqual([]);
  });

  it('does not show a single plain-text sentence with markup, a link or braces other than the count', () => {
    const problems = CORE_LANGUAGES.flatMap((language) =>
      allKeys.filter((key) => /[<>]|https?:|\{\{(?!count\}\})/.test(catalogue(language)[key])).map((key) => `${language}: ${key}`),
    );

    expect(problems).toEqual([]);
  });
});
