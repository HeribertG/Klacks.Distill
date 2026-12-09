// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechModelInstallStateName } from './speech-model-install-state.type';

export interface VoiceStatus {
  readonly ready: boolean;
  readonly reason: string | null;
  readonly spokenReplies: boolean;
  readonly replyVoice: string;
  readonly models: SpeechModelInstallStateName;
}
