// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the Slack add dialog closes with.
 * @param accountId - Id of the new account
 * @param displayName - The name the account row shows (see slackAccountName); null when there is none, then the page
 * names it with its placeholder
 */
export interface SlackAddResult {
  readonly accountId: string;
  readonly displayName: string | null;
}
