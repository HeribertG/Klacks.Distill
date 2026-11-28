// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a failed answer of the Telegram sign-in API into what the dialog does and says: the table "status + kind → what the
 * user sees" of the 1g2 plan, decided by route and status first, then by the body kind (TelegramSignInRefusal), never by a text
 * of the answer. A 401 ends the session. SessionMayRemain always restarts with the Devices hint. On the two start routes no
 * sign-in exists yet, so every failure is final or a restart. On the code, resend and password routes the header
 * X-Distill-Sign-In decides whether the sign-in still exists: "ended" restarts or is final and marks the failure ended (no
 * cancel), "waiting" stays in the step or moves to the password or back to the code. A 404 or a 410 always means "ended"; a 400
 * keeps the step. A 409, 422, 429 or 502 without a readable header, and any other status, is unclear on the code and the
 * password (the server finishes these calls without the request and may have created the account) and keeps the step on the
 * resend. Tries are never counted. A Retry-After is used only from 1 to 3600 seconds. Every call returns a new object.
 * @param route - The route that answered
 * @param error - The error the HttpClient observable emitted
 */
import { HttpErrorResponse } from '@angular/common/http';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { SIGN_IN_STATE_HEADER_NAME } from '../../domain/constants/request-header.constants';
import { TelegramConstants } from '../../domain/constants/telegram.constants';
import { errorKeyFor, GENERIC_ERROR_KEY } from '../../domain/helpers/error-key.helper';
import { signInStateOf } from '../../domain/helpers/sign-in-state.helper';
import { telegramRefusalKindOf } from '../../domain/helpers/telegram-answer-body.helper';
import { SignInState } from '../../domain/models/telegram/sign-in-state.type';
import { TelegramRefusalKind } from '../../domain/models/telegram/telegram-refusal-kind.type';
import { MAILBOX_GONE_KEY } from '../mailboxes/mailbox-text-keys.constants';
import { statusOf } from '../shared/http-status.helper';
import { retryAfterSeconds } from '../shared/retry-after.helper';
import { TelegramFailure } from './telegram-failure.interface';
import { TelegramFailureEffect } from './telegram-failure-effect.type';
import { TelegramRoute } from './telegram-route.type';
import {
  TELEGRAM_ALREADY_EXISTS_KEY,
  TELEGRAM_ALREADY_RENEWING_KEY,
  TELEGRAM_API_CREDENTIALS_KEY,
  TELEGRAM_API_ID_PUBLISHED_KEY,
  TELEGRAM_CODE_FORMAT_KEY,
  TELEGRAM_CODE_INVALID_KEY,
  TELEGRAM_CODE_TRIES_KEY,
  TELEGRAM_EMAIL_LOGIN_KEY,
  TELEGRAM_ENDED_KEY,
  TELEGRAM_EXPIRED_KEY,
  TELEGRAM_NO_FURTHER_DELIVERY_KEY,
  TELEGRAM_NOT_REGISTERED_KEY,
  TELEGRAM_PASSWORD_FORMAT_KEY,
  TELEGRAM_PASSWORD_INVALID_KEY,
  TELEGRAM_PASSWORD_NEEDED_KEY,
  TELEGRAM_PASSWORD_TRIES_KEY,
  TELEGRAM_PHONE_BANNED_KEY,
  TELEGRAM_PHONE_INVALID_KEY,
  TELEGRAM_RATE_LIMITED_KEY,
  TELEGRAM_RATE_LIMITED_LATER_KEY,
  TELEGRAM_RESEND_ENDED_KEY,
  TELEGRAM_RESEND_LATER_KEY,
  TELEGRAM_RESEND_UNCLEAR_KEY,
  TELEGRAM_RESEND_WAIT_KEY,
  TELEGRAM_SESSION_MAY_REMAIN_KEY,
  TELEGRAM_START_INVALID_KEY,
  TELEGRAM_STORED_ACCESS_KEY,
  TELEGRAM_SUPERSEDED_KEY,
  TELEGRAM_TOO_MANY_WAITING_KEY,
  TELEGRAM_TRY_MUCH_LATER_KEY,
  TELEGRAM_UNAVAILABLE_KEY,
  TELEGRAM_UNCLEAR_KEY,
  TELEGRAM_WRONG_ACCOUNT_KEY,
  TELEGRAM_WRONG_PHASE_KEY,
} from './telegram-text-keys.constants';

type FailureParts = Partial<Pick<TelegramFailure, 'returnTo' | 'retryAfterSeconds' | 'devicesHint' | 'refusal' | 'ended'>>;
type RefusalOutcome = readonly [key: string, effect: TelegramFailureEffect];

const NO_DOCUMENTED_KEYS: Readonly<Partial<Record<number, string>>> = {};
const HEADER_STATUSES: readonly number[] = [
  HttpStatus.CONFLICT,
  HttpStatus.UNPROCESSABLE_ENTITY,
  HttpStatus.TOO_MANY_REQUESTS,
  HttpStatus.BAD_GATEWAY,
];
const ENDING_REFUSALS: Readonly<Partial<Record<TelegramRefusalKind, RefusalOutcome>>> = {
  PhoneNumberInvalid: [TELEGRAM_PHONE_INVALID_KEY, 'restart'],
  PhoneNumberBanned: [TELEGRAM_PHONE_BANNED_KEY, 'restart'],
  NotRegistered: [TELEGRAM_NOT_REGISTERED_KEY, 'restart'],
  EmailLoginRequired: [TELEGRAM_EMAIL_LOGIN_KEY, 'restart'],
  WrongAccount: [TELEGRAM_WRONG_ACCOUNT_KEY, 'restart'],
  AccountAlreadyExists: [TELEGRAM_ALREADY_EXISTS_KEY, 'final'],
  RenewalSuperseded: [TELEGRAM_SUPERSEDED_KEY, 'final'],
};

const make = (key: string | null, effect: TelegramFailureEffect, parts: FailureParts = {}): TelegramFailure => ({
  key,
  effect,
  returnTo: parts.returnTo ?? 'phone',
  retryAfterSeconds: parts.retryAfterSeconds ?? null,
  devicesHint: parts.devicesHint ?? false,
  refusal: parts.refusal ?? null,
  ended: parts.ended ?? false,
});

const isStartRoute = (route: TelegramRoute): boolean => route === 'start' || route === 'renew';

const usableWait = (error: unknown): number | null => {
  const seconds = retryAfterSeconds(error);
  return seconds !== null && seconds >= TelegramConstants.RETRY_AFTER_MIN_SECONDS && seconds <= TelegramConstants.WAIT_MAX_SECONDS ? seconds : null;
};

const signInStateOfAnswer = (error: unknown): SignInState =>
  signInStateOf(error instanceof HttpErrorResponse ? error.headers.get(SIGN_IN_STATE_HEADER_NAME) : null);

const endingRefusal = (kind: TelegramRefusalKind | null, ended: boolean): TelegramFailure | null => {
  const outcome = kind === null ? undefined : ENDING_REFUSALS[kind];
  return outcome === undefined ? null : make(outcome[0], outcome[1], { refusal: kind, ended });
};

const waitedOut = (kind: TelegramRefusalKind | null, error: unknown, ended: boolean): TelegramFailure => {
  if (kind === 'TryMuchLater') return make(TELEGRAM_TRY_MUCH_LATER_KEY, 'restart', { refusal: kind, ended });
  const wait = usableWait(error);
  return wait === null
    ? make(TELEGRAM_RATE_LIMITED_LATER_KEY, 'restart', { ended })
    : make(TELEGRAM_RATE_LIMITED_KEY, 'restart', { retryAfterSeconds: wait, ended });
};

const startFailure = (route: TelegramRoute, status: number, kind: TelegramRefusalKind | null, error: unknown): TelegramFailure => {
  const renewal = route === 'renew';
  const end = (key: string, effect: TelegramFailureEffect = 'restart', parts: FailureParts = {}): TelegramFailure =>
    make(key, effect, { ...parts, refusal: kind, ended: true });
  switch (status) {
    case HttpStatus.UNPROCESSABLE_ENTITY:
      if (kind === 'ApiCredentialsInvalid') {
        return renewal ? end(TELEGRAM_STORED_ACCESS_KEY, 'final') : end(TELEGRAM_API_CREDENTIALS_KEY, 'restart', { returnTo: 'entry' });
      }
      if (kind === 'ApiIdPublished') {
        return renewal ? end(TELEGRAM_API_ID_PUBLISHED_KEY, 'final') : end(TELEGRAM_API_ID_PUBLISHED_KEY, 'restart', { returnTo: 'entry' });
      }
      return endingRefusal(kind, true) ?? end(GENERIC_ERROR_KEY);
    case HttpStatus.TOO_MANY_REQUESTS:
      return kind === 'TooManyWaiting' ? end(TELEGRAM_TOO_MANY_WAITING_KEY) : waitedOut(kind, error, true);
    case HttpStatus.BAD_GATEWAY:
      return end(TELEGRAM_UNAVAILABLE_KEY);
    case HttpStatus.BAD_REQUEST:
      return renewal ? end(GENERIC_ERROR_KEY, 'final') : end(TELEGRAM_START_INVALID_KEY, 'restart', { returnTo: 'entry' });
    case HttpStatus.NOT_FOUND:
      return renewal ? end(MAILBOX_GONE_KEY, 'final') : end(GENERIC_ERROR_KEY);
    case HttpStatus.CONFLICT:
      return end(renewal ? TELEGRAM_ALREADY_RENEWING_KEY : GENERIC_ERROR_KEY);
    default:
      return end(errorKeyFor(status, NO_DOCUMENTED_KEYS));
  }
};

const stepRefused = (route: TelegramRoute, kind: TelegramRefusalKind | null, ended: boolean): TelegramFailure => {
  const code = route === 'code';
  if (kind === (code ? 'CodeInvalid' : 'PasswordInvalid')) {
    return ended
      ? make(code ? TELEGRAM_CODE_TRIES_KEY : TELEGRAM_PASSWORD_TRIES_KEY, 'restart', { refusal: kind, ended })
      : make(code ? TELEGRAM_CODE_INVALID_KEY : TELEGRAM_PASSWORD_INVALID_KEY, 'stay', { refusal: kind });
  }
  return endingRefusal(kind, ended) ?? (ended ? make(GENERIC_ERROR_KEY, 'restart', { ended }) : make(GENERIC_ERROR_KEY, 'stay'));
};

const resendFailure = (status: number, kind: TelegramRefusalKind | null, state: SignInState, error: unknown): TelegramFailure => {
  if (!HEADER_STATUSES.includes(status) || status === HttpStatus.UNPROCESSABLE_ENTITY || state === 'missing') {
    return make(TELEGRAM_RESEND_UNCLEAR_KEY, 'stay');
  }
  if (state === 'ended') {
    return make(status === HttpStatus.BAD_GATEWAY ? TELEGRAM_RESEND_ENDED_KEY : TELEGRAM_ENDED_KEY, 'restart', { ended: true });
  }
  switch (status) {
    case HttpStatus.CONFLICT:
      return kind === 'NoFurtherDelivery'
        ? make(TELEGRAM_NO_FURTHER_DELIVERY_KEY, 'stay', { refusal: kind })
        : make(TELEGRAM_PASSWORD_NEEDED_KEY, 'password');
    case HttpStatus.TOO_MANY_REQUESTS: {
      if (kind === 'TryMuchLater') return make(TELEGRAM_TRY_MUCH_LATER_KEY, 'stay', { refusal: kind });
      const wait = usableWait(error);
      return wait === null ? make(TELEGRAM_RESEND_LATER_KEY, 'stay') : make(TELEGRAM_RESEND_WAIT_KEY, 'stay', { retryAfterSeconds: wait });
    }
    default:
      return make(TELEGRAM_RESEND_ENDED_KEY, 'restart');
  }
};

const stepFailure = (route: TelegramRoute, status: number, kind: TelegramRefusalKind | null, state: SignInState, error: unknown): TelegramFailure => {
  if (status === HttpStatus.NOT_FOUND) return make(TELEGRAM_ENDED_KEY, 'restart', { ended: true });
  if (status === HttpStatus.GONE) return make(TELEGRAM_EXPIRED_KEY, 'restart', { ended: true });
  if (route === 'resend') return resendFailure(status, kind, state, error);
  if (status === HttpStatus.BAD_REQUEST) return make(route === 'code' ? TELEGRAM_CODE_FORMAT_KEY : TELEGRAM_PASSWORD_FORMAT_KEY, 'stay');
  if (!HEADER_STATUSES.includes(status) || state === 'missing') return make(TELEGRAM_UNCLEAR_KEY, 'unclear');
  const ended = state === 'ended';
  switch (status) {
    case HttpStatus.CONFLICT:
      if (ended) return make(TELEGRAM_ENDED_KEY, 'restart', { ended });
      return route === 'code' ? make(TELEGRAM_PASSWORD_NEEDED_KEY, 'password') : make(TELEGRAM_WRONG_PHASE_KEY, 'code');
    case HttpStatus.UNPROCESSABLE_ENTITY:
      return stepRefused(route, kind, ended);
    case HttpStatus.TOO_MANY_REQUESTS:
      return waitedOut(kind, error, ended);
    default:
      return make(TELEGRAM_UNAVAILABLE_KEY, 'restart', { ended });
  }
};

export function telegramFailure(route: TelegramRoute, error: unknown): TelegramFailure {
  const status = statusOf(error);
  if (status === HttpStatus.UNAUTHORIZED) return make(null, 'session-ended');
  const kind = telegramRefusalKindOf(error instanceof HttpErrorResponse ? error.error : null);
  if (kind === 'SessionMayRemain') {
    return make(TELEGRAM_SESSION_MAY_REMAIN_KEY, 'restart', { devicesHint: true, refusal: kind, ended: true });
  }
  return isStartRoute(route) ? startFailure(route, status, kind, error) : stepFailure(route, status, kind, signInStateOfAnswer(error), error);
}
