// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The entries both provider dialogs check the same way, as typed: the name, the API version and the text of the priority.
 */
export interface ProviderCommonEntries {
  readonly providerName: string;
  readonly apiVersion: string;
  readonly priorityText: string;
}
