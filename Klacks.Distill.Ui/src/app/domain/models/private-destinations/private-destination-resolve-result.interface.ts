// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PrivateDestinationCandidate } from './private-destination-candidate.interface';
import { PrivateDestinationWriteResult } from './private-destination-write-result.interface';

export interface PrivateDestinationResolveResult extends PrivateDestinationWriteResult {
  readonly candidates: readonly PrivateDestinationCandidate[] | null;
}
