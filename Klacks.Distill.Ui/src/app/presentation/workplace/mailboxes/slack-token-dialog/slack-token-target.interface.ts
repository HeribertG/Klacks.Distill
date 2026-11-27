// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The Slack account whose key is renewed.
 * @param accountId - Id of the account
 * @param displayName - The name the account row shows (resolved, never empty and never a raw Slack team id)
 */
export interface SlackTokenTarget {
  readonly accountId: string;
  readonly displayName: string;
}
