// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { DiagnosticId } from './diagnostic-id.type';
import { DiagnosticState } from './diagnostic-state.type';

export interface DiagnosticLine {
  readonly id: DiagnosticId;
  readonly state: DiagnosticState;
  readonly textKey: string;
}
