// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the Discourse dialog closes with once the forum confirmed the connection.
 * @param accountId - Id of the new or renewed account
 * @param displayName - The name the toast shows: the typed name, otherwise the forum address
 * @param renewed - True when the key of an existing account was renewed, false for a new account
 */
export interface DiscourseAddResult {
  readonly accountId: string;
  readonly displayName: string;
  readonly renewed: boolean;
}
