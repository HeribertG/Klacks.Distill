// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { formatTimeOfDate } from '../../domain/helpers/date-format.helper';
import { dashboardStatus } from '../../testing/dashboard.testing';
import { runLineOf } from './run-line.helper';

const NEXT_MS = Date.parse('2026-11-28T10:30:00Z');

describe('runLineOf', () => {
  it('says since when a pass runs, and only that, while it runs', () => {
    const line = runLineOf(dashboardStatus({ running: true, runningSinceUtc: '2026-11-28T10:15:00Z' }), NEXT_MS, 'en');

    expect(line.key).toBe('run.status.running');
    expect(line.params['time']).toBe(formatTimeOfDate(new Date('2026-11-28T10:15:00Z'), 'en'));
  });

  it('says that a pass runs without a time while its start is not known yet', () => {
    expect(runLineOf(dashboardStatus({ running: true, runningSinceUtc: null }), null, 'en')).toEqual({ key: 'run.status.running-no-time', params: {} });
  });

  it('names the time of the next automatic pass while idle', () => {
    expect(runLineOf(dashboardStatus(), NEXT_MS, 'de')).toEqual({ key: 'dashboard.run.next-at', params: { time: formatTimeOfDate(new Date(NEXT_MS), 'de') } });
  });

  it('names the interval without a known next pass, and says when the automatic pass is off', () => {
    expect(runLineOf(dashboardStatus({ lastPass: null }), null, 'en')).toEqual({ key: 'dashboard.run.every', params: { minutes: 15 } });
    expect(runLineOf(dashboardStatus({ pollingEnabled: false }), null, 'en')).toEqual({ key: 'dashboard.run.off', params: {} });
  });
});
