// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PrivateDestination } from './private-destination.interface';

export interface PrivateDestinations {
  readonly internetMode: boolean;
  readonly locked: boolean;
  readonly maxEntries: number;
  readonly entries: readonly PrivateDestination[];
}
