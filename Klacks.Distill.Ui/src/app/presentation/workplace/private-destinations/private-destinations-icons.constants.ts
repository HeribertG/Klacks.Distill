// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheck, faMagnifyingGlass, faPen, faPlus, faRotateRight, faTrash, faXmark } from '@fortawesome/free-solid-svg-icons';

export const PRIVATE_DESTINATIONS_ICONS = {
  check: faMagnifyingGlass,
  approve: faPlus,
  edit: faPen,
  remove: faTrash,
  save: faCheck,
  cancel: faXmark,
  refresh: faRotateRight,
} as const;
