// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const AI_RING_KEYS = {
  off: 'dashboard.ai.off-short',
  offDescription: 'dashboard.ai.off',
  percent: 'dashboard.ai.percent',
  description: 'dashboard.ai.gauge',
} as const;

export const RUN_RING_KEYS = {
  running: 'dashboard.run.running-short',
  runningDescription: 'run.status.running-no-time',
  off: 'dashboard.run.off-short',
  offDescription: 'dashboard.run.off',
  minutes: 'dashboard.run.minutes',
  interval: 'dashboard.run.interval',
  intervalDescription: 'dashboard.run.every',
  until: 'dashboard.run.until',
  nextIn: 'dashboard.run.next-in',
  nextInOne: 'dashboard.run.next-in-one',
  nextSoon: 'dashboard.run.next-soon',
} as const;
