// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one error type of the device API client. Its message is the fixed code; it never carries the device token, the request or the
 * response body, only the server's one-word refusal when there is one.
 * @param code - What kind of failure it was (by HTTP status, or network, or a malformed answer)
 * @param result - The server's refusal word (for example VersionConflict), or null
 */
import type { VaultApiErrorCode } from './vault-api-error-code.type.js';

export class VaultApiError extends Error {
  constructor(
    readonly code: VaultApiErrorCode,
    readonly result: string | null = null,
  ) {
    super(code);
    this.name = 'VaultApiError';
  }
}
