// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SignalHelperInstallOutcome } from './signal-helper-install-outcome.type';

export interface SignalHelperInstallAnswer {
  readonly outcome: SignalHelperInstallOutcome;
}
