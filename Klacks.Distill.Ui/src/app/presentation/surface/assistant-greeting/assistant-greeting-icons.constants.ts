// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faVolumeHigh, faVolumeXmark, faXmark } from '@fortawesome/free-solid-svg-icons';

export const ASSISTANT_GREETING_ICONS = {
  play: faVolumeHigh,
  stop: faVolumeXmark,
  close: faXmark,
} as const;
