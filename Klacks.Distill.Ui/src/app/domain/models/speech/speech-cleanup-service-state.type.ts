// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechCleanupServiceState } from '../../constants/speech.constants';

export type SpeechCleanupServiceStateName = (typeof SpeechCleanupServiceState)[keyof typeof SpeechCleanupServiceState];
