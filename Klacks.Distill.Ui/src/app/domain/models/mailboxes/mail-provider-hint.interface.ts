// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MailHelpLink } from './mail-help-link.interface';

export interface MailProviderHint {
  readonly textKey: string;
  readonly links: readonly MailHelpLink[];
}
