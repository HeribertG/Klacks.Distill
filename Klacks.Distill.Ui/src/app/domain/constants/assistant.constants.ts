// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Names and limits of the assistant: the events of the stream, the longest question the API accepts, and the translation keys
 * of the ten read skills (shown while one runs) and of every error code.
 */
import { AssistantErrorCode } from '../models/assistant/assistant-error-code.type';

export const ASSISTANT_MESSAGE_MAX_CHARS = 2000;

export const ASSISTANT_STREAM_MAX_PENDING_CHARS = 256 * 1024;

export const AssistantEventNames = {
  STREAM_START: 'stream_start',
  CONTENT: 'content',
  FUNCTION_CALL: 'function_call',
  FUNCTION_RESULT: 'function_result',
  DONE: 'done',
  ERROR: 'error',
} as const;

export const ASSISTANT_ERROR_KEYS: Readonly<Record<AssistantErrorCode, string>> = {
  NoModel: 'assistant.error.no-model',
  BudgetUsedUp: 'assistant.error.budget-used-up',
  TurnRunning: 'assistant.error.turn-running',
  ProviderFailed: 'assistant.error.provider-failed',
  ProviderRateLimited: 'assistant.error.provider-rate-limited',
  TooManyRounds: 'assistant.error.too-many-rounds',
  InvalidRequest: 'assistant.error.invalid-request',
  PseudonymRefused: 'assistant.error.pseudonym-refused',
  Internal: 'assistant.error.internal',
  Unreachable: 'assistant.error.unreachable',
  SessionEnded: 'assistant.error.session-ended',
};

export const ASSISTANT_SKILL_KEYS: Readonly<Record<string, string>> = {
  list_notes: 'assistant.skill.list-notes',
  count_notes: 'assistant.skill.count-notes',
  search_notes: 'assistant.skill.search-notes',
  get_note: 'assistant.skill.get-note',
  get_pipeline_status: 'assistant.skill.get-pipeline-status',
  list_accounts: 'assistant.skill.list-accounts',
  list_failed_messages: 'assistant.skill.list-failed-messages',
  list_bulk_messages: 'assistant.skill.list-bulk-messages',
  get_token_budget: 'assistant.skill.get-token-budget',
  explain_distill: 'assistant.skill.explain-distill',
};

export const ASSISTANT_SKILL_FALLBACK_KEY = 'assistant.skill.other';
