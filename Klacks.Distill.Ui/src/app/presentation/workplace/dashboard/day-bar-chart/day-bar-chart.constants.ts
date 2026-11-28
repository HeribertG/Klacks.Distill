// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const DAY_CHART_GEOMETRY = {
  width: 560,
  height: 170,
  plotLeft: 20,
  plotRight: 550,
  plotTop: 20,
  baseline: 140,
  axisLabelY: 158,
  barShare: 0.74,
  cornerRadius: 4,
  emptyBarHeight: 1,
  unknownBarHeight: 30,
  valueGap: 6,
} as const;

export const DAY_BAR_TITLE_KEYS = {
  unknown: 'dashboard.chart.bar-unknown',
  none: 'dashboard.chart.bar-none',
  one: 'dashboard.chart.bar-one',
  many: 'dashboard.chart.bar-many',
} as const;
