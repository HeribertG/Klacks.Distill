// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The two ring gauges of the dashboard as i18n keys with their numbers. "KI heute": today's token use of the daily budget,
 * green below 80 %, amber from 80 %, red from 100 % (the shown percent may be above 100, the ring stays full); a budget of
 * 0 gives a grey, empty ring "KI aus". "Abruf": only while a pass really runs the ring turns (a short arc, spinning) and says
 * "läuft"; an automatic pass that is off gives a grey, empty ring "aus"; otherwise the ring stands still and says "bereit": full
 * without a known next pass (none since the start, the description names the interval), else the share of the interval left
 * (the description names the whole minutes left, with its own sentence for one minute).
 * @param settings - The general settings with today's token use
 * @param status - The pipeline status
 * @param nextMs - When the next automatic pass is about due (ms since 1970); null when unknown or off
 * @param nowMs - The time of the last status answer (ms since 1970)
 */
import { minutesUntil, remainingPassFraction, tokenUseFraction, tokenUsePercent, usageLevelOf } from '../../domain/helpers/gauge-fraction.helper';
import { RingTone } from '../../domain/models/dashboard/ring-tone.type';
import { UsageLevel } from '../../domain/models/dashboard/usage-level.type';
import { PipelineStatus } from '../../domain/models/pipeline/pipeline-status.interface';
import { DistillSettings } from '../../domain/models/settings/distill-settings.interface';
import { AI_RING_KEYS, RUN_RING_KEYS } from './dashboard-ring-keys.constants';
import { RingView } from './ring-view.interface';

const FULL = 1;
const EMPTY = 0;
const RUNNING_ARC = 0.25;
const ONE_MINUTE = 1;

const USAGE_TONES: Readonly<Record<UsageLevel, RingTone>> = { normal: 'ok', warning: 'warning', over: 'danger' };

const nextPassDescriptionKey = (minutes: number): string => {
  if (minutes <= EMPTY) return RUN_RING_KEYS.nextSoon;
  return minutes === ONE_MINUTE ? RUN_RING_KEYS.nextInOne : RUN_RING_KEYS.nextIn;
};

export function aiRingOf(settings: DistillSettings): RingView {
  const percent = tokenUsePercent(settings.tokensUsedToday, settings.dailyTokenBudget);
  if (percent === null) {
    return { fraction: EMPTY, tone: 'off', valueKey: AI_RING_KEYS.off, labelKey: null, descriptionKey: AI_RING_KEYS.offDescription, params: {}, spinning: false };
  }
  return {
    fraction: tokenUseFraction(settings.tokensUsedToday, settings.dailyTokenBudget),
    tone: USAGE_TONES[usageLevelOf(percent)],
    valueKey: AI_RING_KEYS.percent,
    labelKey: null,
    descriptionKey: AI_RING_KEYS.description,
    params: { percent },
    spinning: false,
  };
}

export function runRingOf(status: PipelineStatus, nextMs: number | null, nowMs: number): RingView {
  if (status.running) {
    return {
      fraction: RUNNING_ARC,
      tone: 'info',
      valueKey: RUN_RING_KEYS.running,
      labelKey: null,
      descriptionKey: RUN_RING_KEYS.runningDescription,
      params: {},
      spinning: true,
    };
  }
  if (!status.pollingEnabled) {
    return { fraction: EMPTY, tone: 'off', valueKey: RUN_RING_KEYS.off, labelKey: null, descriptionKey: RUN_RING_KEYS.offDescription, params: {}, spinning: false };
  }
  if (nextMs === null) {
    return {
      fraction: FULL,
      tone: 'ok',
      valueKey: RUN_RING_KEYS.ready,
      labelKey: null,
      descriptionKey: RUN_RING_KEYS.intervalDescription,
      params: { minutes: status.pollIntervalMinutes },
      spinning: false,
    };
  }
  const minutes = minutesUntil(nextMs, nowMs);
  return {
    fraction: remainingPassFraction(nextMs, nowMs, status.pollIntervalMinutes),
    tone: 'ok',
    valueKey: RUN_RING_KEYS.ready,
    labelKey: null,
    descriptionKey: nextPassDescriptionKey(minutes),
    params: { minutes },
    spinning: false,
  };
}
