// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faComments, faGripVertical, faMicrophone, faPaperPlane, faSpinner, faStop, faVolumeXmark } from '@fortawesome/free-solid-svg-icons';

export const ASSISTANT_BAR_ICONS = {
  grip: faGripVertical,
  send: faPaperPlane,
  stop: faStop,
  overlay: faComments,
  stopSpeaking: faVolumeXmark,
  microphone: faMicrophone,
  recording: faStop,
  working: faSpinner,
} as const;
