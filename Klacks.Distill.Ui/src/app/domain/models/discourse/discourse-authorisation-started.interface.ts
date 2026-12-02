// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the API answers when a Discourse authorisation was started.
 * @param authorisationId - Id of the pending attempt, used to poll and to cancel it
 * @param userCode - The code the owner checks on the forum's page
 * @param activationUrl - The page of the forum where the owner confirms the code
 * @param expiresInSeconds - How long the attempt stays open
 * @param pollIntervalSeconds - How often to ask whether the owner confirmed
 */
export interface DiscourseAuthorisationStarted {
  readonly authorisationId: string;
  readonly userCode: string;
  readonly activationUrl: string;
  readonly expiresInSeconds: number;
  readonly pollIntervalSeconds: number;
}
