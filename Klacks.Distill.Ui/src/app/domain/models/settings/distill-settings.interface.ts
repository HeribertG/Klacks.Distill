// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface DistillSettings {
  readonly noteLanguage: string;
  readonly dailyTokenBudget: number;
  readonly tokensUsedToday: number;
}
