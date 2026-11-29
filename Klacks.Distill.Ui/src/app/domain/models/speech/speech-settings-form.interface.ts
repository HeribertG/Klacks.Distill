// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechEngineName } from './speech-engine.type';

export interface SpeechSettingsForm {
  readonly engine: SpeechEngineName;
  readonly address: string;
  readonly apiKey: string;
  readonly clearKey: boolean;
}
