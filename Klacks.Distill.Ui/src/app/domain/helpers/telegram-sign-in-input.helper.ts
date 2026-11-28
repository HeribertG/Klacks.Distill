// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Checks of what the user types into the Telegram sign-in, before anything is sent, with the rules of the API. The api_id and
 * the api_hash are only trimmed and never changed otherwise (the letter case of the hash stays as typed). The phone number may
 * carry spaces, "-", "(", ")", ".", "/" and a leading "00"; what is sent is "+" and the digits only, which always passes the
 * pattern of the API. The code may carry spaces and "-"; what is sent is the digits only, never an empty code (Telegram would
 * take an empty code as a request for a new one). The two-step password is never trimmed or changed; one of white space only is
 * refused, as the API refuses it. Each check gives an i18n key or the normalised value; none of them keeps or logs the value.
 * @param value - The text as typed
 */
import { TelegramConstants } from '../constants/telegram.constants';

export const TELEGRAM_API_ID_INVALID_KEY = 'telegram-sign-in.entry.api-id-invalid';
export const TELEGRAM_API_HASH_INVALID_KEY = 'telegram-sign-in.entry.api-hash-invalid';
export const TELEGRAM_PASSWORD_EMPTY_KEY = 'telegram-sign-in.password.empty';

const PHONE_SEPARATORS = /[\s\-()./]/g;
const CODE_SEPARATORS = /[\s-]/g;
const INTERNATIONAL_PREFIX = '00';
const PLUS = '+';
const NOTHING = '';

export function telegramApiIdErrorKey(value: string): string | null {
  const trimmed = value.trim();
  if (!TelegramConstants.API_ID_PATTERN.test(trimmed)) return TELEGRAM_API_ID_INVALID_KEY;
  const id = Number(trimmed);
  return id > 0 && id <= TelegramConstants.API_ID_MAX ? null : TELEGRAM_API_ID_INVALID_KEY;
}

export function telegramApiHashErrorKey(value: string): string | null {
  return TelegramConstants.API_HASH_PATTERN.test(value.trim()) ? null : TELEGRAM_API_HASH_INVALID_KEY;
}

export function normalizedTelegramPhone(value: string): string | null {
  const compact = value.replace(PHONE_SEPARATORS, NOTHING);
  const international = compact.startsWith(INTERNATIONAL_PREFIX) ? PLUS + compact.slice(INTERNATIONAL_PREFIX.length) : compact;
  return TelegramConstants.PHONE_PATTERN.test(international) ? international : null;
}

export function normalizedTelegramCode(value: string): string | null {
  const compact = value.replace(CODE_SEPARATORS, NOTHING);
  return TelegramConstants.CODE_PATTERN.test(compact) ? compact : null;
}

export function telegramPasswordErrorKey(value: string): string | null {
  return value.trim() !== NOTHING && value.length <= TelegramConstants.PASSWORD_MAX_LENGTH ? null : TELEGRAM_PASSWORD_EMPTY_KEY;
}
