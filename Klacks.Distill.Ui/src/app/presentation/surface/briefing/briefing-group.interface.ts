// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BriefingPoint } from '../../../domain/models/briefing/briefing-point.interface';

export interface BriefingGroup {
  readonly key: string;
  readonly titleKey: string;
  readonly points: readonly BriefingPoint[];
}
