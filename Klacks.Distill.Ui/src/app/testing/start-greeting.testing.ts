// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Fixtures shared by the specs of the start greeting: an answer of the API with sensible defaults (a full template greeting
 * of the morning with no facts).
 */
import { StartGreetingAnswer } from '../domain/models/assistant/start-greeting-answer.interface';
import { StartGreetingFacts } from '../domain/models/assistant/start-greeting-facts.interface';

export const NO_FACTS: StartGreetingFacts = {
  newNotes: 0,
  openNotes: 0,
  dueToday: 0,
  dueTomorrow: 0,
  overdue: 0,
  urgent: 0,
  failingAccounts: 0,
  signInLost: false,
};

export const startGreetingOf = (overrides: Partial<StartGreetingAnswer> = {}): StartGreetingAnswer => ({
  kind: 'Full',
  source: 'Template',
  text: null,
  daypart: 'Morning',
  facts: NO_FACTS,
  fallbackReason: null,
  tokens: { input: 0, output: 0 },
  day: '2026-12-03',
  ...overrides,
});

export const factsOf = (overrides: Partial<StartGreetingFacts> = {}): StartGreetingFacts => ({ ...NO_FACTS, ...overrides });
