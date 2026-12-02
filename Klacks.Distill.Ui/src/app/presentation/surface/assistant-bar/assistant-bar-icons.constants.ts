// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faComments, faPaperPlane, faStop, faVolumeXmark } from '@fortawesome/free-solid-svg-icons';

export const ASSISTANT_BAR_ICONS = {
  send: faPaperPlane,
  stop: faStop,
  overlay: faComments,
  stopSpeaking: faVolumeXmark,
} as const;
