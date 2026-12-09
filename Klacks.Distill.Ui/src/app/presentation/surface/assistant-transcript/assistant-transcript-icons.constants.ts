// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCircleInfo, faRobot, faTrash, faUser, faVolumeHigh, faVolumeXmark, faXmark } from '@fortawesome/free-solid-svg-icons';

export const ASSISTANT_TRANSCRIPT_ICONS = {
  clear: faTrash,
  close: faXmark,
  withoutLookup: faCircleInfo,
  assistant: faRobot,
  owner: faUser,
  speak: faVolumeHigh,
  stopSpeaking: faVolumeXmark,
} as const;
