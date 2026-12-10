// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faPen, faRotateRight, faTrash, faXmark } from '@fortawesome/free-solid-svg-icons';

export const SENDER_BLOCK_ICONS = {
  edit: faPen,
  remove: faTrash,
  save: faCheck,
  cancel: faXmark,
  refresh: faRotateRight,
} as const;
