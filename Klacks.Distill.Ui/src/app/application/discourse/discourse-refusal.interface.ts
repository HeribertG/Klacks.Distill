// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a dialog shows for a refused start of a Discourse authorisation.
 * @param key - i18n key of the sentence for the status
 * @param retryAfterSeconds - For a 429: the wait the API named, in seconds; null when none was named and for every other status
 */
export interface DiscourseRefusal {
  readonly key: string;
  readonly retryAfterSeconds: number | null;
}
