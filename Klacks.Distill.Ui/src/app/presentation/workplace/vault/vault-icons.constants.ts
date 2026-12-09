// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faDownload, faKey, faLinkSlash, faRotateRight, faTrash } from '@fortawesome/free-solid-svg-icons';

export const VAULT_ICONS = {
  pair: faKey,
  download: faDownload,
  revoke: faLinkSlash,
  delete: faTrash,
  refresh: faRotateRight,
} as const;
