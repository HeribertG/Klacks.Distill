// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechEngineName } from './speech-engine.type';

export interface SpeechSettings {
  readonly engine: SpeechEngineName;
  readonly localSttUrl: string | null;
  readonly hasApiKey: boolean;
  readonly spokenReplies: boolean;
  readonly replyVoice: string;
}
