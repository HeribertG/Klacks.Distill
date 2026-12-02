// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faCircleCheck, faCircleXmark, faRotateRight, faSpinner } from '@fortawesome/free-solid-svg-icons';

export const SPEECH_SETTINGS_ICONS = {
  refresh: faRotateRight,
  ready: faCircleCheck,
  notReady: faCircleXmark,
  loading: faSpinner,
} as const;
