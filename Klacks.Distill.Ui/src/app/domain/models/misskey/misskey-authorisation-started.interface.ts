// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the API answers when a Misskey authorisation (MiAuth) was started.
 * @param authorisationId - Id of the pending attempt, used to poll and to cancel it
 * @param authorizeUrl - The consent page of the owner's server; it holds the session, so it is shown nowhere but as the link and never logged
 * @param expiresInSeconds - How long the attempt stays open
 * @param pollIntervalSeconds - How often to ask whether the owner confirmed
 */
export interface MisskeyAuthorisationStarted {
  readonly authorisationId: string;
  readonly authorizeUrl: string;
  readonly expiresInSeconds: number;
  readonly pollIntervalSeconds: number;
}
