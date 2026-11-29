// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechEngineName } from './speech-engine.type';
import { SpeechReasonName } from './speech-reason.type';

export interface SpeechStatus {
  readonly engine: SpeechEngineName;
  readonly ready: boolean;
  readonly reason: SpeechReasonName | null;
}
