// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faArrowsRotate, faPlus, faPowerOff, faSpinner, faToggleOff, faToggleOn, faTrash } from '@fortawesome/free-solid-svg-icons';

export const MODEL_ICONS = {
  add: faPlus,
  sync: faArrowsRotate,
  syncing: faSpinner,
  switchModel: faPowerOff,
  remove: faTrash,
  on: faToggleOn,
  off: faToggleOff,
} as const;
