// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface StartGreetingFacts {
  readonly newNotes: number;
  readonly openNotes: number;
  readonly dueToday: number;
  readonly dueTomorrow: number;
  readonly overdue: number;
  readonly urgent: number;
  readonly failingAccounts: number;
  readonly signInLost: boolean;
}
