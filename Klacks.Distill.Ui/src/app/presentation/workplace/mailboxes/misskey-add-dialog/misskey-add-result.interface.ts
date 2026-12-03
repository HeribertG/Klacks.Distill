// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the Misskey dialog closes with once the server confirmed the connection.
 * @param accountId - Id of the new or renewed account
 * @param displayName - The name the toast shows: the typed name, otherwise the server address
 * @param renewed - True when the token of an existing account was renewed, false for a new account
 */
export interface MisskeyAddResult {
  readonly accountId: string;
  readonly displayName: string;
  readonly renewed: boolean;
}
