// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a change of the "do not ask again" choice for the open links in Outlook of a Microsoft mailbox came to.
 * @param stored - True when the API stored the choice
 * @param errorKey - i18n key of the reason it was not stored; null when it was stored, and for a 401; empty when the recovery-way
 *   toast already said it
 */
export interface OpenLinksDeclinedChange {
  readonly stored: boolean;
  readonly errorKey: string | null;
}
