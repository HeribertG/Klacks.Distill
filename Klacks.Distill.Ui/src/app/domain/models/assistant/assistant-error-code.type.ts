// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The reason an assistant turn did not give an answer. The first nine are the codes of the API (the enum AssistantErrorCode);
 * Unreachable (no answer from Distill at all, or the connection broke) and SessionEnded (HTTP 401) are decided by the client.
 */
export type AssistantErrorCode =
  | 'NoModel'
  | 'BudgetUsedUp'
  | 'TurnRunning'
  | 'ProviderFailed'
  | 'ProviderRateLimited'
  | 'TooManyRounds'
  | 'InvalidRequest'
  | 'PseudonymRefused'
  | 'Internal'
  | 'Unreachable'
  | 'SessionEnded';
