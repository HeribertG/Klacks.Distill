// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ProviderCommonEntries } from './provider-common-entries.interface';

/**
 * The entries of the "add provider" dialog that are checked before sending, as typed: the common entries, the id, the
 * address and whether the provider needs a key (the address rule depends on it).
 */
export interface ProviderAddEntries extends ProviderCommonEntries {
  readonly providerId: string;
  readonly baseUrl: string;
  readonly requiresApiKey: boolean;
}
