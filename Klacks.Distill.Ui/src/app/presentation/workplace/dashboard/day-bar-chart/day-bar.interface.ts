// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface DayBar {
  readonly dayKey: string;
  readonly count: number | null;
  readonly today: boolean;
  readonly dateLabel: string;
  readonly titleKey: string;
  readonly path: string;
  readonly x: number;
  readonly width: number;
  readonly height: number;
  readonly centreX: number;
  readonly topY: number;
  readonly axisLabel: boolean;
}
