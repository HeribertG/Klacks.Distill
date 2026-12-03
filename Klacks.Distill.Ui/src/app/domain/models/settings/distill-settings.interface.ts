// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { StartGreetingMode } from './start-greeting-mode.type';

export interface DistillSettings {
  readonly noteLanguage: string;
  readonly dailyTokenBudget: number;
  readonly tokensUsedToday: number;
  readonly startGreeting: StartGreetingMode;
}
