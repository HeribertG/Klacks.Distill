// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faChevronDown, faChevronRight, faVolumeHigh, faVolumeXmark } from '@fortawesome/free-solid-svg-icons';

export const EXPLANATION_ICONS = {
  open: faChevronDown,
  closed: faChevronRight,
  read: faVolumeHigh,
  stop: faVolumeXmark,
} as const;
