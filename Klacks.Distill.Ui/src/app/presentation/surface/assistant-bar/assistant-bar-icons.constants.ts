// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { faAngleRight, faComments, faGripVertical, faMicrophone, faPaperPlane, faRobot, faRotateLeft, faSpinner, faStop, faVolumeXmark } from '@fortawesome/free-solid-svg-icons';

export const ASSISTANT_BAR_ICONS = {
  grip: faGripVertical,
  robot: faRobot,
  fold: faAngleRight,
  send: faPaperPlane,
  stop: faStop,
  overlay: faComments,
  stopSpeaking: faVolumeXmark,
  microphone: faMicrophone,
  recording: faStop,
  working: faSpinner,
  original: faRotateLeft,
} as const;
