// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Body of PUT /api/settings: noteLanguage and dailyTokenBudget are required. noteLanguage is a short language code (trimmed); dailyTokenBudget
 * is a whole number from 0 to 100000000, where 0 means that no AI call is made at all. assistantPseudonymize is the switch of the
 * assistant; left out, the API keeps the stored value.
 */
export interface UpdateDistillSettingsRequest {
  readonly noteLanguage: string;
  readonly dailyTokenBudget: number;
  readonly assistantPseudonymize?: boolean;
}
