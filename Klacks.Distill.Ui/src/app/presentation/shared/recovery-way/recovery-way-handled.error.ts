// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer of the recovery-way interceptor: the request was only announced (202) or refused for a session signed in with a recovery
 * code (403 with the restricted mark), and the interceptor already told the owner in a toast. The caller shows nothing more and treats
 * it as neither success nor its own failure.
 */
export class RecoveryWayHandledError extends Error {
  constructor() {
    super('The request was announced or refused on the recovery way; the owner was told already.');
    this.name = 'RecoveryWayHandledError';
  }
}
