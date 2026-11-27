// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const AiSettingsLimits = {
  MODEL_ID_MAX_LENGTH: 100,
  API_MODEL_ID_MAX_LENGTH: 100,
  MODEL_NAME_MAX_LENGTH: 200,
  API_KEY_MAX_LENGTH: 800,
  BASE_URL_MAX_LENGTH: 500,
  NOTE_LANGUAGE_MAX_LENGTH: 10,
  DAILY_BUDGET_MIN: 0,
  DAILY_BUDGET_MAX: 100_000_000,
} as const;

export const NOTE_LANGUAGE_SUGGESTIONS: readonly string[] = ['de', 'en', 'fr', 'it', 'es'];
export const NOTE_LANGUAGE_PATTERN = /^[A-Za-z]{2,3}(-[A-Za-z0-9]{2,8}){0,2}$/;
export const MODEL_ID_PATTERN = /^(?!\s*\.+\s*$)[^/]+$/;
export const MODEL_ID_SLASH_REPLACEMENT = '-';
