// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCircleCheck, faCircleXmark, faRotateRight, faSpinner, faVolumeHigh, faVolumeXmark } from '@fortawesome/free-solid-svg-icons';

export const SPEECH_VOICE_ICONS = {
  refresh: faRotateRight,
  ready: faCircleCheck,
  notReady: faCircleXmark,
  loading: faSpinner,
  sample: faVolumeHigh,
  stopSample: faVolumeXmark,
} as const;
