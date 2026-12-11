// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PrivateDestinationCandidateState } from './private-destination-candidate-state.type';

export interface PrivateDestinationCandidate {
  readonly network: string;
  readonly state: PrivateDestinationCandidateState;
}
