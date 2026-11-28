// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpErrorResponse, HttpHeaders } from '@angular/common/http';
import { TelegramFailure } from './telegram-failure.interface';
import { telegramFailure } from './telegram-failure.helper';
import { TelegramRoute } from './telegram-route.type';

const PROBLEM = { type: 'https://tools.ietf.org/html/rfc9110', title: 'Not Found', status: 404, traceId: 'x' };
const W = 'waiting';
const X = 'ended';
const NONE = null;
const answer = (status: number, body: unknown = null, signIn: string | null = NONE, retryAfter: string | null = null): HttpErrorResponse => {
  let headers = new HttpHeaders();
  if (signIn !== null) headers = headers.set('X-Distill-Sign-In', signIn);
  if (retryAfter !== null) headers = headers.set('Retry-After', retryAfter);
  return new HttpErrorResponse({ status, error: body, headers });
};
const kind = (value: string): { kind: string } => ({ kind: value });
const E = 'telegram-sign-in.error.';

type Row = [
  id: string,
  route: TelegramRoute,
  status: number,
  body: unknown,
  signIn: string | null,
  retryAfter: string | null,
  key: string | null,
  effect: TelegramFailure['effect'],
  returnTo: TelegramFailure['returnTo'],
  devicesHint: boolean,
  ended: boolean,
];

const ALL: readonly TelegramRoute[] = ['start', 'renew', 'code', 'resend', 'password'];
const START_ROUTES: readonly TelegramRoute[] = ['start', 'renew'];
const STEP_ROUTES: readonly TelegramRoute[] = ['code', 'password'];
const THREE_STEP_ROUTES: readonly TelegramRoute[] = ['code', 'resend', 'password'];

const rows: readonly Row[] = [
  ...ALL.map((route): Row => ['F1', route, 401, null, NONE, null, null, 'session-ended', 'phone', false, false]),
  ...START_ROUTES.map((route): Row => ['F2', route, 502, kind('SessionMayRemain'), NONE, null, `${E}session-may-remain`, 'restart', 'phone', true, true]),
  ...THREE_STEP_ROUTES.flatMap((route) =>
    [X, NONE].map((signIn): Row => ['F2', route, 502, kind('SessionMayRemain'), signIn, null, `${E}session-may-remain`, 'restart', 'phone', true, true]),
  ),
  ['F3', 'start', 400, PROBLEM, NONE, null, `${E}start-invalid`, 'restart', 'entry', false, true],
  ['F4', 'renew', 400, PROBLEM, NONE, null, 'errors.generic', 'final', 'phone', false, true],
  ['F5', 'renew', 404, PROBLEM, NONE, null, 'mailboxes.error.gone', 'final', 'phone', false, true],
  ['F6', 'renew', 409, null, NONE, null, `${E}already-renewing`, 'restart', 'phone', false, true],
  ['F7', 'start', 422, kind('ApiCredentialsInvalid'), NONE, null, `${E}api-credentials`, 'restart', 'entry', false, true],
  ['F8', 'renew', 422, kind('ApiCredentialsInvalid'), NONE, null, `${E}stored-access`, 'final', 'phone', false, true],
  ['F9', 'start', 422, kind('ApiIdPublished'), NONE, null, `${E}api-id-published`, 'restart', 'entry', false, true],
  ['F10', 'renew', 422, kind('ApiIdPublished'), NONE, null, `${E}api-id-published`, 'final', 'phone', false, true],
  ...START_ROUTES.map((route): Row => ['F11', route, 422, kind('PhoneNumberInvalid'), NONE, null, `${E}phone-invalid`, 'restart', 'phone', false, true]),
  ...START_ROUTES.map((route): Row => ['F12', route, 422, kind('PhoneNumberBanned'), NONE, null, `${E}phone-banned`, 'restart', 'phone', false, true]),
  ...START_ROUTES.map((route): Row => ['F13', route, 422, kind('NotRegistered'), NONE, null, `${E}not-registered`, 'restart', 'phone', false, true]),
  ...START_ROUTES.map((route): Row => ['F14', route, 422, kind('EmailLoginRequired'), NONE, null, `${E}email-login`, 'restart', 'phone', false, true]),
  ['F15', 'renew', 422, kind('WrongAccount'), NONE, null, `${E}wrong-account`, 'restart', 'phone', false, true],
  ...START_ROUTES.map((route): Row => ['F16', route, 422, kind('AccountAlreadyExists'), NONE, null, `${E}already-exists`, 'final', 'phone', false, true]),
  ['F17', 'renew', 422, kind('RenewalSuperseded'), NONE, null, `${E}superseded`, 'final', 'phone', false, true],
  ...START_ROUTES.flatMap((route) =>
    [null, kind('SomethingNew'), kind('CodeInvalid')].map((body): Row => ['F18', route, 422, body, NONE, null, 'errors.generic', 'restart', 'phone', false, true]),
  ),
  ...START_ROUTES.map((route): Row => ['F19', route, 429, kind('TooManyWaiting'), NONE, null, `${E}too-many-waiting`, 'restart', 'phone', false, true]),
  ...START_ROUTES.map((route): Row => ['F20', route, 429, kind('TryMuchLater'), NONE, '3600', `${E}try-much-later`, 'restart', 'phone', false, true]),
  ...START_ROUTES.map((route): Row => ['F21', route, 429, null, NONE, '120', `${E}rate-limited`, 'restart', 'phone', false, true]),
  ...START_ROUTES.flatMap((route) =>
    [null, '0', 'Fri, 27 Nov 2026 10:00:00 GMT'].map((retryAfter): Row => ['F22', route, 429, null, NONE, retryAfter, `${E}rate-limited-later`, 'restart', 'phone', false, true]),
  ),
  ...START_ROUTES.map((route): Row => ['F23', route, 502, null, NONE, null, `${E}telegram-unavailable`, 'restart', 'phone', false, true]),
  ...START_ROUTES.map((route): Row => ['F24', route, 0, null, NONE, null, 'errors.unreachable', 'restart', 'phone', false, true]),
  ...START_ROUTES.flatMap((route) => [403, 413, 415, 500, 503].map((status): Row => ['F25', route, status, null, NONE, null, 'errors.generic', 'restart', 'phone', false, true])),
  ['F25', 'start', 404, PROBLEM, NONE, null, 'errors.generic', 'restart', 'phone', false, true],
  ['F25', 'start', 409, null, NONE, null, 'errors.generic', 'restart', 'phone', false, true],
  ['F26', 'code', 400, PROBLEM, NONE, null, `${E}code-format`, 'stay', 'phone', false, false],
  ['F27', 'password', 400, PROBLEM, NONE, null, `${E}password-format`, 'stay', 'phone', false, false],
  ...STEP_ROUTES.map((route): Row => ['F28', route, 404, PROBLEM, NONE, null, `${E}ended`, 'restart', 'phone', false, true]),
  ...STEP_ROUTES.flatMap((route) => [X, NONE].map((signIn): Row => ['F29', route, 410, PROBLEM, signIn, null, `${E}expired`, 'restart', 'phone', false, true])),
  ['F30', 'code', 409, PROBLEM, W, null, `${E}password-needed`, 'password', 'phone', false, false],
  ['F31', 'password', 409, PROBLEM, W, null, `${E}wrong-phase`, 'code', 'phone', false, false],
  ['F32', 'code', 422, kind('CodeInvalid'), W, null, `${E}code-invalid`, 'stay', 'phone', false, false],
  ['F33', 'code', 422, kind('CodeInvalid'), X, null, `${E}code-tries`, 'restart', 'phone', false, true],
  ['F34', 'password', 422, kind('PasswordInvalid'), W, null, `${E}password-invalid`, 'stay', 'phone', false, false],
  ['F35', 'password', 422, kind('PasswordInvalid'), X, null, `${E}password-tries`, 'restart', 'phone', false, true],
  ['F36', 'code', 422, kind('NotRegistered'), X, null, `${E}not-registered`, 'restart', 'phone', false, true],
  ...STEP_ROUTES.map((route): Row => ['F37', route, 422, kind('WrongAccount'), X, null, `${E}wrong-account`, 'restart', 'phone', false, true]),
  ...STEP_ROUTES.map((route): Row => ['F38', route, 422, kind('AccountAlreadyExists'), X, null, `${E}already-exists`, 'final', 'phone', false, true]),
  ...STEP_ROUTES.map((route): Row => ['F39', route, 422, kind('RenewalSuperseded'), X, null, `${E}superseded`, 'final', 'phone', false, true]),
  ...STEP_ROUTES.flatMap((route) => [null, kind('SomethingNew')].map((body): Row => ['F40', route, 422, body, W, null, 'errors.generic', 'stay', 'phone', false, false])),
  ...STEP_ROUTES.flatMap((route) => [null, kind('SomethingNew')].map((body): Row => ['F41', route, 422, body, X, null, 'errors.generic', 'restart', 'phone', false, true])),
  ...STEP_ROUTES.map((route): Row => ['F42', route, 429, kind('TryMuchLater'), X, '3600', `${E}try-much-later`, 'restart', 'phone', false, true]),
  ...STEP_ROUTES.map((route): Row => ['F43', route, 429, null, X, '45', `${E}rate-limited`, 'restart', 'phone', false, true]),
  ...STEP_ROUTES.map((route): Row => ['F44', route, 429, null, X, null, `${E}rate-limited-later`, 'restart', 'phone', false, true]),
  ...STEP_ROUTES.map((route): Row => ['F45', route, 502, null, X, null, `${E}telegram-unavailable`, 'restart', 'phone', false, true]),
  ...STEP_ROUTES.flatMap((route) =>
    ([[409, PROBLEM], [422, kind('CodeInvalid')], [422, kind('PasswordInvalid')], [429, null], [502, null]] as const).flatMap(([status, body]) =>
      [NONE, 'gone'].map((signIn): Row => ['F46', route, status, body, signIn, null, `${E}unclear`, 'unclear', 'phone', false, false]),
    ),
  ),
  ...STEP_ROUTES.flatMap((route) => [0, 403, 413, 415, 500, 503].map((status): Row => ['F47', route, status, null, NONE, null, `${E}unclear`, 'unclear', 'phone', false, false])),
  ['F48', 'resend', 404, PROBLEM, NONE, null, `${E}ended`, 'restart', 'phone', false, true],
  ['F49', 'resend', 409, PROBLEM, W, null, `${E}password-needed`, 'password', 'phone', false, false],
  ['F50', 'resend', 409, kind('NoFurtherDelivery'), W, null, `${E}no-further-delivery`, 'stay', 'phone', false, false],
  ['F51', 'resend', 429, null, W, '37', `${E}resend-wait`, 'stay', 'phone', false, false],
  ['F52', 'resend', 429, kind('TryMuchLater'), W, '3600', `${E}try-much-later`, 'stay', 'phone', false, false],
  ...[null, '0', '7200', 'Fri, 27 Nov 2026 10:00:00 GMT'].map((retryAfter): Row => ['F53', 'resend', 429, null, W, retryAfter, `${E}resend-later`, 'stay', 'phone', false, false]),
  ['F54', 'resend', 502, null, X, null, `${E}resend-ended`, 'restart', 'phone', false, true],
  ...([[409, PROBLEM], [409, kind('NoFurtherDelivery')], [429, null], [502, null]] as const).map(
    ([status, body]): Row => ['F55', 'resend', status, body, NONE, null, `${E}resend-unclear`, 'stay', 'phone', false, false],
  ),
  ...[0, 403, 413, 415, 500, 503].map((status): Row => ['F56', 'resend', status, null, NONE, null, `${E}resend-unclear`, 'stay', 'phone', false, false]),
  ...THREE_STEP_ROUTES.map((route): Row => ['F57', route, 409, PROBLEM, X, null, `${E}ended`, 'restart', 'phone', false, true]),
  ['F58', 'resend', 429, null, X, '30', `${E}ended`, 'restart', 'phone', false, true],
  ['F59', 'resend', 400, PROBLEM, NONE, null, `${E}resend-unclear`, 'stay', 'phone', false, false],
  ['F59', 'resend', 422, kind('CodeInvalid'), W, null, `${E}resend-unclear`, 'stay', 'phone', false, false],
  ...STEP_ROUTES.map((route): Row => ['F60', route, 502, null, W, null, `${E}telegram-unavailable`, 'restart', 'phone', false, false]),
  ['F60', 'code', 429, null, W, '45', `${E}rate-limited`, 'restart', 'phone', false, false],
  ['F61', 'code', 422, kind('AccountAlreadyExists'), W, null, `${E}already-exists`, 'final', 'phone', false, false],
  ['F61', 'password', 422, kind('WrongAccount'), W, null, `${E}wrong-account`, 'restart', 'phone', false, false],
];

describe('telegramFailure', () => {
  it.each(rows)(
    '%s: %s answered %i (%j, X-Distill-Sign-In %j, Retry-After %j)',
    (_id, route, status, body, signIn, retryAfter, key, effect, returnTo, devicesHint, ended) => {
      const failure = telegramFailure(route, answer(status, body, signIn, retryAfter));

      expect(failure.key).toBe(key);
      expect(failure.effect).toBe(effect);
      expect(failure.returnTo).toBe(returnTo);
      expect(failure.devicesHint).toBe(devicesHint);
      expect(failure.ended).toBe(ended);
    },
  );

  it('hands over the wait of a 429 only when it is 1 to 3600 seconds', () => {
    expect(telegramFailure('start', answer(429, null, NONE, '120')).retryAfterSeconds).toBe(120);
    expect(telegramFailure('resend', answer(429, null, W, '37')).retryAfterSeconds).toBe(37);
    expect(telegramFailure('code', answer(429, null, X, '3600')).retryAfterSeconds).toBe(3600);
    expect(telegramFailure('code', answer(429, null, X, '3601')).retryAfterSeconds).toBeNull();
    expect(telegramFailure('code', answer(429, null, X, '0')).retryAfterSeconds).toBeNull();
    expect(telegramFailure('start', answer(429, kind('TryMuchLater'), NONE, '3600')).retryAfterSeconds).toBeNull();
    expect(telegramFailure('start', answer(502, null, NONE, '120')).retryAfterSeconds).toBeNull();
  });

  it('names the refusal kind of a known body and none otherwise', () => {
    expect(telegramFailure('code', answer(422, kind('CodeInvalid'), W)).refusal).toBe('CodeInvalid');
    expect(telegramFailure('resend', answer(409, kind('NoFurtherDelivery'), W)).refusal).toBe('NoFurtherDelivery');
    expect(telegramFailure('renew', answer(429, kind('TooManyWaiting'))).refusal).toBe('TooManyWaiting');
    expect(telegramFailure('code', answer(404, PROBLEM)).refusal).toBeNull();
  });

  it('never counts tries: the same refused code stays every time, and only the header "ended" ends the sign-in', () => {
    const waiting = answer(422, kind('CodeInvalid'), W);

    expect([1, 2, 3, 4].map(() => telegramFailure('code', waiting).effect)).toEqual(['stay', 'stay', 'stay', 'stay']);
    expect(telegramFailure('code', answer(422, kind('CodeInvalid'), X)).effect).toBe('restart');
  });

  it('treats an error that is no HTTP answer like status 0', () => {
    expect(telegramFailure('code', new Error('x')).effect).toBe('unclear');
    expect(telegramFailure('resend', new Error('x')).key).toBe(`${E}resend-unclear`);
    expect(telegramFailure('start', new Error('x')).key).toBe('errors.unreachable');
  });

  it('never takes a text from the answer body', () => {
    const failure = telegramFailure('start', answer(422, { kind: 'PhoneNumberInvalid', detail: '+41791234567 leaked' }));

    expect(JSON.stringify(failure)).not.toContain('leaked');
    expect(JSON.stringify(failure)).not.toContain('+41791234567');
  });

  it('gives a new object for every answer, so the dialog sees two restarts in a row', () => {
    const error = answer(422, kind('PhoneNumberInvalid'));

    expect(telegramFailure('start', error)).not.toBe(telegramFailure('start', error));
  });
});
