// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The account whose name and icon are changed, with what the API reports for it.
 * @param accountId - Id of the account
 * @param shownName - The name the account row shows (resolved, never empty and never a raw Slack team id), for the title
 * @param name - The resolved name to start the field with (see accountName); empty when the account has no usable name
 * @param kind - The kind of account, for the default icon
 * @param iconKey - The chosen icon; null when the account shows the default of its kind
 */
import { AccountIconKey } from '../../../../domain/models/mailboxes/account-icon-key.type';
import { SourceKind } from '../../../../domain/models/mailboxes/source-kind.type';

export interface AccountAppearanceTarget {
  readonly accountId: string;
  readonly shownName: string;
  readonly name: string;
  readonly kind: SourceKind;
  readonly iconKey: AccountIconKey | null;
}
