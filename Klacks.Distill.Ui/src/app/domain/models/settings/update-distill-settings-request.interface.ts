// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { StartGreetingMode } from './start-greeting-mode.type';

/**
 * Body of PUT /api/settings: noteLanguage and dailyTokenBudget are required. noteLanguage is a short language code (trimmed);
 * dailyTokenBudget is a whole number from 0 to 100000000, where 0 means that no AI call is made at all. startGreeting is optional:
 * left out, the stored mode of the start greeting stays.
 */
export interface UpdateDistillSettingsRequest {
  readonly noteLanguage: string;
  readonly dailyTokenBudget: number;
  readonly startGreeting?: StartGreetingMode;
}
