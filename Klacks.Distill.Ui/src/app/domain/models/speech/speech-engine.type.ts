// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechEngine } from '../../constants/speech.constants';

export type SpeechEngineName = (typeof SpeechEngine)[keyof typeof SpeechEngine];
