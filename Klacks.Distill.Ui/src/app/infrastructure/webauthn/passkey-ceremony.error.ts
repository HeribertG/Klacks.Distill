// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PasskeyFailure } from '../../domain/models/session/passkey-failure.type';

const ERROR_NAME = 'PasskeyCeremonyError';

/** The browser part of a passkey ceremony ended without an answer; reason says why. */
export class PasskeyCeremonyError extends Error {
  constructor(readonly reason: PasskeyFailure) {
    super(`Passkey ceremony ended: ${reason}`);
    this.name = ERROR_NAME;
  }
}
