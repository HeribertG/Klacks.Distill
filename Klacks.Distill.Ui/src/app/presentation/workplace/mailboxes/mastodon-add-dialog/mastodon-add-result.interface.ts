// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the Mastodon add dialog closes with.
 * @param accountId - Id of the new account
 * @param displayName - The name the account row shows: the typed name, otherwise the account name on the instance
 */
export interface MastodonAddResult {
  readonly accountId: string;
  readonly displayName: string;
}
