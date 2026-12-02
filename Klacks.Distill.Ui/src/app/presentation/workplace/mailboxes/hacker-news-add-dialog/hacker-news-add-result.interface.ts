// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the Hacker News add dialog closes with.
 * @param accountId - Id of the new account
 * @param displayName - The name the account row shows: the typed name, otherwise the user name
 */
export interface HackerNewsAddResult {
  readonly accountId: string;
  readonly displayName: string;
}
