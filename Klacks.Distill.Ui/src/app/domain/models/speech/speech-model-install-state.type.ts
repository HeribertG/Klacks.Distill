// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechModelInstallState } from '../../constants/speech.constants';

export type SpeechModelInstallStateName = (typeof SpeechModelInstallState)[keyof typeof SpeechModelInstallState];
