// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConnectionTestKind } from './connection-test-kind.type';

export interface ConnectionTestResult {
  readonly ok: boolean;
  readonly kind: ConnectionTestKind;
  readonly messageCount: number | null;
}
