// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The Mastodon account whose key is renewed.
 * @param accountId - Id of the account
 * @param displayName - The name the account row shows (resolved, never empty)
 */
export interface MastodonTokenTarget {
  readonly accountId: string;
  readonly displayName: string;
}
