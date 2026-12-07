// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builds the fixed sentence of a start greeting that comes without model text, as a list of translatable parts. A short greeting
 * is the one line "welcome back". A full greeting is an opening of the day part (one of three variants) and then at most two of the
 * facts that are not zero, in the order of their weight (a lost sign-in, an account that cannot be read, overdue, due today, urgent,
 * due tomorrow, new); when no fact is left, the line "nothing urgent". A fresh installation that still lacks a first setup step gets
 * the welcome instead: glad you chose Distill, help with the setup, and that first step (an AI provider, else a first source). The
 * reminder of the channel guide (ContinueChannelSetup) is no welcome: that greeting stays the normal one, and the reminder is shown
 * apart from the sentence. Each fact has a key for one and a key for several. nextGreetingVariant
 * gives the number of the opening after the one used last, so the same opening never comes twice in a row.
 * @param answer - The greeting the API answered
 * @param variant - Which of the three openings of the day part to use
 * @param last - The stored number of the opening used last, or null when there is none
 */
import {
  GREETING_FACT_KEYS,
  GREETING_FIRST_STEP_KEYS,
  GREETING_NOTHING_URGENT_KEY,
  GREETING_OPENING_KEYS,
  GREETING_SHORT_KEY,
  GREETING_VARIANTS,
  GREETING_WELCOME_KEY,
  START_GREETING_MAX_FACTS,
} from '../constants/start-greeting.constants';
import { GreetingPart } from '../models/assistant/greeting-part.interface';
import { StartGreetingAnswer } from '../models/assistant/start-greeting-answer.interface';
import { StartGreetingFacts } from '../models/assistant/start-greeting-facts.interface';
import { GreetingVariantValue } from '../models/preferences/greeting-variant-value.type';
import { isWelcomeStep } from './greeting-welcome-step.helper';

interface FactRule {
  readonly countOf: (facts: StartGreetingFacts) => number;
  readonly oneKey: string;
  readonly otherKey: string;
}

const FACT_RULES: readonly FactRule[] = [
  { countOf: (facts) => (facts.signInLost ? 1 : 0), oneKey: GREETING_FACT_KEYS.SIGN_IN_LOST, otherKey: GREETING_FACT_KEYS.SIGN_IN_LOST },
  { countOf: (facts) => facts.failingAccounts, oneKey: GREETING_FACT_KEYS.FAILING_ONE, otherKey: GREETING_FACT_KEYS.FAILING_OTHER },
  { countOf: (facts) => facts.overdue, oneKey: GREETING_FACT_KEYS.OVERDUE_ONE, otherKey: GREETING_FACT_KEYS.OVERDUE_OTHER },
  { countOf: (facts) => facts.dueToday, oneKey: GREETING_FACT_KEYS.DUE_TODAY_ONE, otherKey: GREETING_FACT_KEYS.DUE_TODAY_OTHER },
  { countOf: (facts) => facts.urgent, oneKey: GREETING_FACT_KEYS.URGENT_ONE, otherKey: GREETING_FACT_KEYS.URGENT_OTHER },
  { countOf: (facts) => facts.dueTomorrow, oneKey: GREETING_FACT_KEYS.DUE_TOMORROW_ONE, otherKey: GREETING_FACT_KEYS.DUE_TOMORROW_OTHER },
  { countOf: (facts) => facts.newNotes, oneKey: GREETING_FACT_KEYS.NEW_ONE, otherKey: GREETING_FACT_KEYS.NEW_OTHER },
];

const factParts = (facts: StartGreetingFacts): GreetingPart[] =>
  FACT_RULES.map((rule) => ({ rule, count: rule.countOf(facts) }))
    .filter((entry) => entry.count > 0)
    .slice(0, START_GREETING_MAX_FACTS)
    .map((entry) => ({ key: entry.count === 1 ? entry.rule.oneKey : entry.rule.otherKey, count: entry.count }));

export function greetingPartsOf(answer: StartGreetingAnswer, variant: GreetingVariantValue): GreetingPart[] {
  if (answer.kind === 'Short') return [{ key: GREETING_SHORT_KEY, count: 0 }];
  const firstStep = answer.facts.firstStep;
  if (isWelcomeStep(firstStep)) {
    return [
      { key: GREETING_WELCOME_KEY, count: 0 },
      { key: GREETING_FIRST_STEP_KEYS[firstStep], count: 0 },
    ];
  }
  const facts = factParts(answer.facts);
  const opening: GreetingPart = { key: GREETING_OPENING_KEYS[answer.daypart][GREETING_VARIANTS.indexOf(variant)], count: 0 };
  return [opening, ...(facts.length > 0 ? facts : [{ key: GREETING_NOTHING_URGENT_KEY, count: 0 }])];
}

export function nextGreetingVariant(last: string | null): GreetingVariantValue {
  const index = GREETING_VARIANTS.findIndex((variant) => variant === last);
  return GREETING_VARIANTS[(index + 1) % GREETING_VARIANTS.length];
}
