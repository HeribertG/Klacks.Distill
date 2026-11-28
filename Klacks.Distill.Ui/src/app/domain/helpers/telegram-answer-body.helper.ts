// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the answer bodies of the Telegram sign-in without a cast. A started sign-in has a non-empty signInId and the strings
 * codeDelivery and expiresUtc (the signInId alone is read apart, so an answer with a usable id and unusable rest can still be
 * cancelled); a completed one has a non-empty accountId, the boolean renewed and the string displayName. The
 * resend wait (resendAfterSeconds of a started sign-in and of a sent new code) is read only as a whole number from 0 to 3600;
 * anything else gives null, so no countdown is invented. The refusal kind is read only from a body { kind } whose kind is one of
 * the 15 names of the API (TelegramSignInRefusal 0 to 14); a ProblemDetails body, an empty body, a number or an unknown kind gives
 * null. No other text of a body is ever used.
 * @param body - The body of the answer, as HttpClient hands it over
 */
import { TelegramConstants } from '../constants/telegram.constants';
import { TelegramRefusalKind } from '../models/telegram/telegram-refusal-kind.type';
import { TelegramSignInCompleted } from '../models/telegram/telegram-sign-in-completed.interface';
import { TelegramSignInStarted } from '../models/telegram/telegram-sign-in-started.interface';

const REFUSAL_KINDS: readonly TelegramRefusalKind[] = [
  'ApiCredentialsInvalid',
  'ApiIdPublished',
  'PhoneNumberInvalid',
  'PhoneNumberBanned',
  'NotRegistered',
  'CodeInvalid',
  'PasswordInvalid',
  'WrongAccount',
  'AccountAlreadyExists',
  'EmailLoginRequired',
  'TryMuchLater',
  'SessionMayRemain',
  'RenewalSuperseded',
  'TooManyWaiting',
  'NoFurtherDelivery',
];

const isRecord = (value: unknown): value is Readonly<Record<string, unknown>> =>
  typeof value === 'object' && value !== null && !Array.isArray(value);

const isFilledText = (value: unknown): value is string => typeof value === 'string' && value !== '';

export function isTelegramSignInStarted(body: unknown): body is TelegramSignInStarted {
  return isRecord(body) && isFilledText(body['signInId']) && typeof body['codeDelivery'] === 'string' && typeof body['expiresUtc'] === 'string';
}

export function telegramSignInIdOf(body: unknown): string | null {
  return isRecord(body) && isFilledText(body['signInId']) ? body['signInId'] : null;
}

export function isTelegramSignInCompleted(body: unknown): body is TelegramSignInCompleted {
  return isRecord(body) && isFilledText(body['accountId']) && typeof body['renewed'] === 'boolean' && typeof body['displayName'] === 'string';
}

export function telegramRefusalKindOf(body: unknown): TelegramRefusalKind | null {
  if (!isRecord(body)) return null;
  const kind = body['kind'];
  return REFUSAL_KINDS.find((known) => known === kind) ?? null;
}

export function resendAfterSecondsOf(body: unknown): number | null {
  if (!isRecord(body)) return null;
  const seconds = body['resendAfterSeconds'];
  return typeof seconds === 'number' && Number.isInteger(seconds) && seconds >= 0 && seconds <= TelegramConstants.WAIT_MAX_SECONDS
    ? seconds
    : null;
}
