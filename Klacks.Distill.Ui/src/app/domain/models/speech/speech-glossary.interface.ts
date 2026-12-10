// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechGlossaryBuiltInEntry } from './speech-glossary-built-in-entry.interface';
import { SpeechGlossaryEntry } from './speech-glossary-entry.interface';

export interface SpeechGlossary {
  readonly builtIn: readonly SpeechGlossaryBuiltInEntry[];
  readonly own: readonly SpeechGlossaryEntry[];
}
