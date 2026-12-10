// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const AI_RING_KEYS = {
  off: 'dashboard.ai.off-short',
  offDescription: 'dashboard.ai.off',
  percent: 'dashboard.ai.percent',
  description: 'dashboard.ai.gauge',
} as const;

export const RUN_RING_KEYS = {
  running: 'dashboard.run.running-short',
  ready: 'dashboard.run.ready',
  runningDescription: 'run.status.running-no-time',
  off: 'dashboard.run.off-short',
  offDescription: 'dashboard.run.off',
  intervalDescription: 'dashboard.run.every',
  nextIn: 'dashboard.run.next-in',
  nextInOne: 'dashboard.run.next-in-one',
  nextSoon: 'dashboard.run.next-soon',
} as const;

export const RUN_LINE_KEYS = {
  running: 'run.status.running',
  runningNoTime: 'run.status.running-no-time',
  off: 'dashboard.run.off',
  every: 'dashboard.run.every',
  nextAt: 'dashboard.run.next-at',
} as const;
