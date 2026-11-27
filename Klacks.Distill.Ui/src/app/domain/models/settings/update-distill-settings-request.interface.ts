// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Body of PUT /api/settings: both values are required. noteLanguage is a short language code (trimmed); dailyTokenBudget
 * is a whole number from 0 to 100000000, where 0 means that no AI call is made at all.
 */
export interface UpdateDistillSettingsRequest {
  readonly noteLanguage: string;
  readonly dailyTokenBudget: number;
}
