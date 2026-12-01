// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a dialog shows for a refused Mastodon write (adding an account or renewing its key).
 * @param key - i18n key of the sentence for the status
 * @param missingScopes - For a 412: the rights the key lacks, by name; empty otherwise
 * @param writableScopes - For a 412: the rights of the key's application that are not read-only, by name; empty otherwise
 * @param retryAfterSeconds - For a 429: the wait the instance named, in seconds; null when none was named and for every other status
 */
export interface MastodonRefusal {
  readonly key: string;
  readonly missingScopes: readonly string[];
  readonly writableScopes: readonly string[];
  readonly retryAfterSeconds: number | null;
}
