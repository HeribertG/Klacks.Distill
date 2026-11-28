// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the Telegram dialog does with a failed answer of the sign-in API (the table "status + kind → what the user sees").
 * @param key - i18n key of the sentence; null only for a session that ended (the sign-in page takes over)
 * @param effect - stay in the step, restart at returnTo, go to the password or back to the code, unclear, final, or the session ended
 * @param returnTo - Where a restart begins: the entry of api_id and api_hash, or the phone number
 * @param retryAfterSeconds - The wait Telegram asked for (1 to 3600 seconds); null when none was named
 * @param devicesHint - True when the user must look under Devices in Telegram (the session may remain)
 * @param refusal - The body kind, when the answer had one of the known kinds
 * @param ended - True when the server holds no sign-in any more after this answer (X-Distill-Sign-In "ended", a 404, a 410, or a
 *   start route); the service then never sends a cancel
 */
import { TelegramRefusalKind } from '../../domain/models/telegram/telegram-refusal-kind.type';
import { TelegramFailureEffect } from './telegram-failure-effect.type';
import { TelegramReturnStep } from './telegram-return-step.type';

export interface TelegramFailure {
  readonly key: string | null;
  readonly effect: TelegramFailureEffect;
  readonly returnTo: TelegramReturnStep;
  readonly retryAfterSeconds: number | null;
  readonly devicesHint: boolean;
  readonly refusal: TelegramRefusalKind | null;
  readonly ended: boolean;
}
