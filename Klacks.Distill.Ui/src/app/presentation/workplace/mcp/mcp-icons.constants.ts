// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faCopy, faPlus, faRotateRight, faTrash, faTriangleExclamation, faXmark } from '@fortawesome/free-solid-svg-icons';

export const MCP_ICONS = {
  add: faPlus,
  create: faCheck,
  cancel: faXmark,
  close: faXmark,
  copy: faCopy,
  revoke: faTrash,
  refresh: faRotateRight,
  warning: faTriangleExclamation,
} as const;
