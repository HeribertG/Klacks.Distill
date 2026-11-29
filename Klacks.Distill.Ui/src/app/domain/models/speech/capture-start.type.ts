// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MicrophoneFailure } from './microphone-failure.type';

export type CaptureStart = 'started' | 'cancelled' | MicrophoneFailure;
