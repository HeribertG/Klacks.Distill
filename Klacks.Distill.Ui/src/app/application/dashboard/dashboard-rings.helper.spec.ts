// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { dashboardStatus } from '../../testing/dashboard.testing';
import { aiRingOf, runRingOf } from './dashboard-rings.helper';

const MINUTE = 60000;
const settings = (tokensUsedToday: number, dailyTokenBudget: number) => ({ noteLanguage: 'de', dailyTokenBudget, tokensUsedToday, startGreeting: 'Model' as const });

describe('aiRingOf', () => {
  it('shows the use in green below 80 %, amber from 80 % and red from 100 %, with the real percent', () => {
    expect(aiRingOf(settings(640, 1000))).toMatchObject({ fraction: 0.64, tone: 'ok', valueKey: 'dashboard.ai.percent', params: { percent: 64 } });
    expect(aiRingOf(settings(800, 1000))).toMatchObject({ tone: 'warning', params: { percent: 80 } });
    expect(aiRingOf(settings(1500, 1000))).toMatchObject({ fraction: 1, tone: 'danger', params: { percent: 150 } });
  });

  it('shows a grey, empty ring "AI off" with a budget of 0', () => {
    expect(aiRingOf(settings(0, 0))).toMatchObject({ fraction: 0, tone: 'off', valueKey: 'dashboard.ai.off-short', descriptionKey: 'dashboard.ai.off' });
  });
});

describe('runRingOf', () => {
  it('turns a short arc and says "running" only while a pass runs', () => {
    expect(runRingOf(dashboardStatus({ running: true }), 0, 0)).toMatchObject({
      fraction: 0.25,
      tone: 'info',
      valueKey: 'dashboard.run.running-short',
      spinning: true,
    });
    expect(runRingOf(dashboardStatus(), 4 * MINUTE, 0).spinning).toBe(false);
    expect(runRingOf(dashboardStatus({ lastPass: null }), null, 0).spinning).toBe(false);
  });

  it('shows a grey, empty ring when the automatic pass is off', () => {
    expect(runRingOf(dashboardStatus({ pollingEnabled: false }), null, 0)).toMatchObject({
      fraction: 0,
      tone: 'off',
      valueKey: 'dashboard.run.off-short',
      spinning: false,
    });
  });

  it('stands still as "ready" and describes the interval when no next pass is known', () => {
    expect(runRingOf(dashboardStatus({ lastPass: null }), null, 0)).toMatchObject({
      fraction: 1,
      valueKey: 'dashboard.run.ready',
      labelKey: null,
      descriptionKey: 'dashboard.run.every',
      params: { minutes: 15 },
    });
  });

  it('stands still as "ready" with the share of the interval left, and describes the minutes left', () => {
    expect(runRingOf(dashboardStatus(), 4 * MINUTE, 0)).toMatchObject({
      tone: 'ok',
      valueKey: 'dashboard.run.ready',
      labelKey: null,
      descriptionKey: 'dashboard.run.next-in',
      params: { minutes: 4 },
    });
    expect(runRingOf(dashboardStatus(), 3 * MINUTE, 0).fraction).toBeCloseTo(0.2);
    expect(runRingOf(dashboardStatus(), MINUTE, 0)).toMatchObject({ descriptionKey: 'dashboard.run.next-in-one', params: { minutes: 1 } });
    expect(runRingOf(dashboardStatus(), -MINUTE, 0)).toMatchObject({ fraction: 0, descriptionKey: 'dashboard.run.next-soon', params: { minutes: 0 } });
  });
});
