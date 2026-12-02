// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * assistantPseudonymize is the switch of the assistant: while it is on, names, addresses and numbers are masked before the
 * assistant's requests go to a model that is not at a local address.
 */
export interface DistillSettings {
  readonly noteLanguage: string;
  readonly dailyTokenBudget: number;
  readonly tokensUsedToday: number;
  readonly assistantPseudonymize: boolean;
}
