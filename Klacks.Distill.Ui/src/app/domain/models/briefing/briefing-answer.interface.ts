// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { BriefingPoint } from './briefing-point.interface';

export interface BriefingAnswer {
  readonly offered: boolean;
  readonly sinceUtc: string;
  readonly untilUtc: string;
  readonly newCount: number;
  readonly points: readonly BriefingPoint[];
  readonly pauseHours: number;
}
