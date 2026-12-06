// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { IconDefinition } from '@fortawesome/fontawesome-svg-core';
import {
  faCircle,
  faCircleCheck,
  faCircleXmark,
  faClipboardCheck,
  faMicrophone,
  faMinus,
  faPlay,
  faRotateRight,
  faSpinner,
  faStop,
} from '@fortawesome/free-solid-svg-icons';
import { DiagnosticState } from '../../../domain/models/speech/diagnostic-state.type';

export const SPEECH_MICROPHONE_TEST_ICONS = {
  refresh: faRotateRight,
  runCheck: faClipboardCheck,
  record: faMicrophone,
  stopRecording: faStop,
  play: faPlay,
  stopPlayback: faStop,
} as const;

export const DIAGNOSTIC_STATE_ICONS: Readonly<Record<DiagnosticState, IconDefinition>> = {
  pending: faCircle,
  running: faSpinner,
  ok: faCircleCheck,
  failed: faCircleXmark,
  skipped: faMinus,
};
