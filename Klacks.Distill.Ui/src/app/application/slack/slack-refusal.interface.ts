// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a dialog shows for a refused Slack write (adding an account or renewing its key).
 * @param key - i18n key of the sentence for the status
 * @param missingScopes - For a 412: the missing permissions known from the manifest, by name; empty otherwise
 * @param retryAfterSeconds - For a 429: the wait Slack named, in seconds; null when none was named and for every other status
 */
export interface SlackRefusal {
  readonly key: string;
  readonly missingScopes: readonly string[];
  readonly retryAfterSeconds: number | null;
}
