// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one message for a refused authenticator code of a protected change (removing or replacing the authenticator, new recovery
 * codes): the next code after a confirmed step-up, the lock with its wait, or the key of the HTTP status (wrong code, not possible).
 * @param error - The error the request emitted
 */
import { LOCKED_WITH_WAIT_KEY, NEXT_CODE_AFTER_STEP_UP_KEY, TOTP_DISABLE_ERROR_KEYS } from '../../../application/session/session-error-keys.constants';
import { statusOf } from '../../../application/shared/http-status.helper';
import { lockedWaitMinutes } from '../../../application/shared/lock-wait.helper';
import { errorKeyFor } from '../../../domain/helpers/error-key.helper';
import { StepUpConfirmedError } from './step-up-confirmed.error';
import { TotpCodeError } from './totp-code-error.interface';

export function totpCodeErrorKey(error: unknown): TotpCodeError {
  if (error instanceof StepUpConfirmedError) return { key: NEXT_CODE_AFTER_STEP_UP_KEY, params: {} };
  const minutes = lockedWaitMinutes(error);
  if (minutes !== null) return { key: LOCKED_WITH_WAIT_KEY, params: { minutes } };
  return { key: errorKeyFor(statusOf(error), TOTP_DISABLE_ERROR_KEYS), params: {} };
}