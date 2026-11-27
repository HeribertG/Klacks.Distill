// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AccountIconKey } from '../../domain/models/mailboxes/account-icon-key.type';

/**
 * What the owner changed in the look of an account; a field that is left out stays as it is.
 * @param displayName - The new name
 * @param iconKey - The new icon key; null goes back to the default of the kind
 */
export interface AccountAppearanceChange {
  readonly displayName?: string;
  readonly iconKey?: AccountIconKey | null;
}
