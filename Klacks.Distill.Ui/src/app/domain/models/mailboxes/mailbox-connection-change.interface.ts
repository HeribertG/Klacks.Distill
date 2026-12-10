// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConnectionTestResult } from './connection-test-result.interface';

export interface MailboxConnectionChange {
  readonly saved: boolean;
  readonly test: ConnectionTestResult;
}
