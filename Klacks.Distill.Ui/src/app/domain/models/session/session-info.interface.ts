// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SessionState } from './session-state.type';

export interface SessionInfo {
  readonly state: SessionState;
  readonly passwordMinLength: number;
  readonly passwordMaxLength: number;
}
