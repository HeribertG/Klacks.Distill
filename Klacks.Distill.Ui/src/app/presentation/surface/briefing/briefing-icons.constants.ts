// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCheckDouble, faChevronRight, faNewspaper, faVolumeHigh, faVolumeXmark, faXmark } from '@fortawesome/free-solid-svg-icons';

export const BRIEFING_ICONS = {
  open: faNewspaper,
  close: faXmark,
  seen: faCheckDouble,
  read: faVolumeHigh,
  stop: faVolumeXmark,
  jump: faChevronRight,
} as const;
