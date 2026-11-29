// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SpeechStatus } from './speech-status.interface';

export type StatusAnswer = { readonly status: SpeechStatus } | { readonly failure: number };
