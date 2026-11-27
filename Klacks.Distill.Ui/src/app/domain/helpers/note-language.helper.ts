// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Checks a note language code like the API: 2-3 letters, up to two more parts of 2-8 letters or digits, at most 10
 * characters, ASCII only. The value is trimmed first because the page sends it trimmed.
 * @param value - What the owner typed
 */
import { AiSettingsLimits, NOTE_LANGUAGE_PATTERN } from '../constants/ai-settings-limits.constants';

export function isValidNoteLanguage(value: string): boolean {
  const code = value.trim();
  return code.length <= AiSettingsLimits.NOTE_LANGUAGE_MAX_LENGTH && NOTE_LANGUAGE_PATTERN.test(code);
}
