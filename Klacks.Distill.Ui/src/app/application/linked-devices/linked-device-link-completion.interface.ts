// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What a finished link produced.
 * @param accountId - The new or re-linked account
 * @param renewed - True for a re-link of a stored account
 */
export interface LinkedDeviceLinkCompletion {
  readonly accountId: string;
  readonly renewed: boolean;
}
