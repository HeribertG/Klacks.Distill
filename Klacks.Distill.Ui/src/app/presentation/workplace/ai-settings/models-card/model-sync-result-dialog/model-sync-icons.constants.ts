// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCircleInfo, faTriangleExclamation } from '@fortawesome/free-solid-svg-icons';

export const MODEL_SYNC_ICONS = {
  skipped: faTriangleExclamation,
  incomplete: faCircleInfo,
} as const;
