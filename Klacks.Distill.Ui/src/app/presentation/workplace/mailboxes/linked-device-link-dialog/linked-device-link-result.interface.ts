// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the WhatsApp/Signal dialog closes with once the phone linked the device and Distill stored the account.
 * @param accountId - Id of the new or re-linked account
 * @param displayName - The name the toast shows: the typed name, otherwise the name of the network; for a re-link the stored name
 * @param renewed - True for a re-link of a stored account
 */
export interface LinkedDeviceLinkResult {
  readonly accountId: string;
  readonly displayName: string;
  readonly renewed: boolean;
}
