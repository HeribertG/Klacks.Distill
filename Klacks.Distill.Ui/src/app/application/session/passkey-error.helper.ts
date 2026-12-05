// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of a failed passkey step: a browser failure by its reason (cancelled, unsupported, already known, failed), an API
 * refusal by its status in the given table.
 * @param error - What the passkey observable failed with
 * @param keys - The keys by HTTP status of this step
 */
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { PasskeyCeremonyError } from '../../infrastructure/webauthn/passkey-ceremony.error';
import { statusOf } from '../shared/http-status.helper';
import { PASSKEY_FAILURE_KEYS } from './session-error-keys.constants';

export function passkeyErrorKey(error: unknown, keys: Readonly<Partial<Record<number, string>>>): string {
  return error instanceof PasskeyCeremonyError ? PASSKEY_FAILURE_KEYS[error.reason] : errorKeyFor(statusOf(error), keys);
}
