// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faAngleDown, faAngleRight, faCircleCheck, faCirclePlus, faCircleXmark, faPowerOff, faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';

export const SYNC_LOG_ICONS = {
  added: faCirclePlus,
  failed: faTriangleExclamation,
  removed: faPowerOff,
  testPassed: faCircleCheck,
  testFailed: faCircleXmark,
  collapsed: faAngleRight,
  expanded: faAngleDown,
} as const;
