// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { VoiceActivityState } from '../models/speech/voice-activity-state.interface';
import { bargeInConfirmed, nextVoiceActivity, pauseEndsRecording, VOICE_ACTIVITY_START } from './voice-activity.helper';

const THRESHOLD = 0.01;
const BLOCK_MS = 128;
const LOUD = 0.05;
const SOFT = 0.005;
const QUIET = 0.001;

const run = (levels: number[], threshold = THRESHOLD, releaseFactor?: number): VoiceActivityState =>
  levels.reduce((state, rms) => nextVoiceActivity(state, rms, threshold, BLOCK_MS, releaseFactor), VOICE_ACTIVITY_START);

describe('voice activity', () => {
  it('counts no silence before speech was heard, so a quiet start never ends a recording', () => {
    const state = run([QUIET, QUIET, QUIET, QUIET, QUIET, QUIET, QUIET, QUIET, QUIET, QUIET]);

    expect(state).toEqual({ heard: false, speechMs: 0, silentMs: 0 });
    expect(pauseEndsRecording(state, 500)).toBe(false);
  });

  it('starts speech above the threshold and counts the pause after it', () => {
    const state = run([LOUD, QUIET, QUIET, QUIET, QUIET]);

    expect(state.heard).toBe(true);
    expect(state.silentMs).toBe(4 * BLOCK_MS);
    expect(pauseEndsRecording(state, 500)).toBe(true);
    expect(pauseEndsRecording(state, 600)).toBe(false);
  });

  it('keeps speech going above the release level, and a soft block alone never starts it', () => {
    expect(run([SOFT, SOFT]).heard).toBe(false);

    const state = run([LOUD, SOFT, SOFT]);

    expect(state.speechMs).toBe(3 * BLOCK_MS);
    expect(state.silentMs).toBe(0);
  });

  it('counts soft words after a short quiet block as speech, not as a pause, without starting a new run', () => {
    const state = run([LOUD, QUIET, SOFT]);

    expect(state.silentMs).toBe(0);
    expect(state.speechMs).toBe(0);
  });

  it('resets the pause with every new speech block', () => {
    const state = run([LOUD, QUIET, QUIET, LOUD, QUIET]);

    expect(state.silentMs).toBe(BLOCK_MS);
    expect(state.speechMs).toBe(0);
  });

  it('confirms an interruption only after a continuous run of at least 400 ms', () => {
    expect(bargeInConfirmed(run([LOUD, LOUD, LOUD]))).toBe(false);
    expect(bargeInConfirmed(run([LOUD, LOUD, LOUD, LOUD]))).toBe(true);
    expect(bargeInConfirmed(run([LOUD, LOUD, QUIET, LOUD, LOUD]))).toBe(false);
  });

  it('ignores the level of a spoken reply under a raised threshold', () => {
    const raised = THRESHOLD * 2.5;

    expect(run([0.02, 0.02, 0.02, 0.02, 0.02], raised).heard).toBe(false);
    expect(bargeInConfirmed(run([0.03, 0.03, 0.03, 0.03], raised))).toBe(true);
  });

  it('with a release factor of 1, needs every block above the raised threshold, so one peak plus echo never interrupts', () => {
    const raised = THRESHOLD * 2.5;

    expect(bargeInConfirmed(run([0.03, 0.02, 0.02, 0.02, 0.02, 0.02], raised, 1))).toBe(false);
    expect(bargeInConfirmed(run([0.03, 0.02, 0.02, 0.02, 0.02, 0.02], raised))).toBe(true);
    expect(bargeInConfirmed(run([0.03, 0.03, 0.03, 0.03], raised, 1))).toBe(true);
  });
});
