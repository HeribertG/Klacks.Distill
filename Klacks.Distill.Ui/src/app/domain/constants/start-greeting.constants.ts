// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { GreetingDaypart } from '../models/assistant/greeting-daypart.type';
import { GuidedFirstStep } from '../models/assistant/guided-first-step.type';
import { GreetingVariantValue } from '../models/preferences/greeting-variant-value.type';
import { MILLISECONDS_PER_SECOND } from './time.constants';

const REQUEST_WAIT_SECONDS = 10;
const BUBBLE_SHOWN_SECONDS = 15;

export const START_GREETING_WAIT_MS = REQUEST_WAIT_SECONDS * MILLISECONDS_PER_SECOND;
export const START_GREETING_HIDE_AFTER_MS = BUBBLE_SHOWN_SECONDS * MILLISECONDS_PER_SECOND;
export const START_GREETING_MAX_FACTS = 2;
export const GREETING_VARIANTS: readonly GreetingVariantValue[] = ['0', '1', '2'];

export const GREETING_SHORT_KEY = 'assistant.greeting.short';
export const GREETING_NOTHING_URGENT_KEY = 'assistant.greeting.fact.nothing-urgent';
export const GREETING_WELCOME_KEY = 'assistant.greeting.welcome';

export const GREETING_FIRST_STEP_KEYS: Readonly<Record<GuidedFirstStep, string>> = {
  ConnectAi: 'assistant.greeting.first-step.connect-ai',
  ConnectSource: 'assistant.greeting.first-step.connect-source',
};

export const GREETING_GUIDE_QUESTION_KEYS: Readonly<Record<GuidedFirstStep, string>> = {
  ConnectAi: 'assistant.greeting.guide.question',
  ConnectSource: 'assistant.greeting.guide.question-channels',
};

export const GREETING_OPENING_KEYS: Readonly<Record<GreetingDaypart, readonly [string, string, string]>> = {
  Morning: ['assistant.greeting.opening.morning.1', 'assistant.greeting.opening.morning.2', 'assistant.greeting.opening.morning.3'],
  Afternoon: ['assistant.greeting.opening.afternoon.1', 'assistant.greeting.opening.afternoon.2', 'assistant.greeting.opening.afternoon.3'],
  Evening: ['assistant.greeting.opening.evening.1', 'assistant.greeting.opening.evening.2', 'assistant.greeting.opening.evening.3'],
};

export const GREETING_FACT_KEYS = {
  SIGN_IN_LOST: 'assistant.greeting.fact.sign-in-lost',
  FAILING_ONE: 'assistant.greeting.fact.failing-accounts.one',
  FAILING_OTHER: 'assistant.greeting.fact.failing-accounts.other',
  OVERDUE_ONE: 'assistant.greeting.fact.overdue.one',
  OVERDUE_OTHER: 'assistant.greeting.fact.overdue.other',
  DUE_TODAY_ONE: 'assistant.greeting.fact.due-today.one',
  DUE_TODAY_OTHER: 'assistant.greeting.fact.due-today.other',
  URGENT_ONE: 'assistant.greeting.fact.urgent.one',
  URGENT_OTHER: 'assistant.greeting.fact.urgent.other',
  DUE_TOMORROW_ONE: 'assistant.greeting.fact.due-tomorrow.one',
  DUE_TOMORROW_OTHER: 'assistant.greeting.fact.due-tomorrow.other',
  NEW_ONE: 'assistant.greeting.fact.new.one',
  NEW_OTHER: 'assistant.greeting.fact.new.other',
} as const;
