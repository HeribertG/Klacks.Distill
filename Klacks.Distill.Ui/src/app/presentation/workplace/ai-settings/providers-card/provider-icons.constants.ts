// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faKey, faMagnifyingGlass, faMinus, faPen, faPlus, faToggleOff, faToggleOn, faTrash, faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';

export const PROVIDER_ICONS = {
  keyStored: faKey,
  keyMissing: faTriangleExclamation,
  keyNotNeeded: faMinus,
  on: faToggleOn,
  off: faToggleOff,
  edit: faPen,
  add: faPlus,
  discover: faMagnifyingGlass,
  remove: faTrash,
} as const;
