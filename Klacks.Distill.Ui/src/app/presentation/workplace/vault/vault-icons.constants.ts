// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faKey, faLinkSlash, faRotateRight, faTrash } from '@fortawesome/free-solid-svg-icons';

export const VAULT_ICONS = {
  pair: faKey,
  revoke: faLinkSlash,
  delete: faTrash,
  refresh: faRotateRight,
} as const;
