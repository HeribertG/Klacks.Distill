// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechReason } from '../../constants/speech.constants';

export type SpeechReasonName = (typeof SpeechReason)[keyof typeof SpeechReason];
