// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faPlus, faToggleOff, faToggleOn, faTrash } from '@fortawesome/free-solid-svg-icons';

export const MODEL_ICONS = {
  add: faPlus,
  remove: faTrash,
  on: faToggleOn,
  off: faToggleOff,
} as const;
