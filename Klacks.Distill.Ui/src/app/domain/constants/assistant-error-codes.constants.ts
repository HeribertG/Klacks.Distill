// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The error codes of an assistant turn. The server codes are the enum AssistantErrorCode of the API; the client codes are decided by
 * the client. The types of the codes are derived from these two lists, so there is one place to maintain.
 */
export const ASSISTANT_SERVER_ERROR_CODES = [
  'NoModel',
  'BudgetUsedUp',
  'TurnRunning',
  'ProviderFailed',
  'ProviderRateLimited',
  'TooManyRounds',
  'InvalidRequest',
  'PseudonymRefused',
  'Internal',
] as const;

export const ASSISTANT_CLIENT_ERROR_CODES = ['Unreachable', 'SessionEnded'] as const;
