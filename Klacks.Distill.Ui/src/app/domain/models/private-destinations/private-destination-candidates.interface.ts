// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PrivateDestinationCandidate } from './private-destination-candidate.interface';

export interface PrivateDestinationCandidates {
  readonly candidates: readonly PrivateDestinationCandidate[];
}
