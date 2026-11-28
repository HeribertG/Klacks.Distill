// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faKey, faMinus, faPen, faToggleOff, faToggleOn, faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';

export const PROVIDER_ICONS = {
  keyStored: faKey,
  keyMissing: faTriangleExclamation,
  keyNotNeeded: faMinus,
  on: faToggleOn,
  off: faToggleOff,
  edit: faPen,
} as const;
