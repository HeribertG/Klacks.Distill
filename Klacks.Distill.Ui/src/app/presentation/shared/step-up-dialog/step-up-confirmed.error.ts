// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The answer of the fresh sign-in interceptor for a request that carried a one-time code: the step-up was confirmed, but the request is
 * not sent again because the step-up used the time step of that code. The dialog asks for the next code and sends it itself.
 */
export class StepUpConfirmedError extends Error {
  constructor() {
    super('The step-up was confirmed; send the request again with the next code.');
    this.name = 'StepUpConfirmedError';
  }
}
