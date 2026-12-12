// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechCleanupServiceStateName } from './speech-cleanup-service-state.type';
import { SpeechEngineName } from './speech-engine.type';

export interface SpeechSettings {
  readonly engine: SpeechEngineName;
  readonly spokenReplies: boolean;
  readonly replyVoice: string;
  readonly aiCorrection: boolean;
  readonly cleanup: boolean;
  readonly cleanupService: SpeechCleanupServiceStateName;
  readonly cleanupOftenSlow: boolean;
}
