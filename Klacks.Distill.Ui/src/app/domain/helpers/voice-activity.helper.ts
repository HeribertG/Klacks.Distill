// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Voice activity of the microphone, block by block, without timers: the time is the length of each block. A block louder than
 * the threshold starts speech; once speech was heard, a block louder than the release level (a part of the threshold) also
 * counts as speech, so soft words do not count as a pause. speechMs is the length of the current unbroken run of speech (zero
 * after a quiet block; only a block above the threshold starts a new run), silentMs the quiet time since the last block of
 * speech once speech was heard. pauseEndsRecording says when a recording may end by itself (speech was heard, then
 * the pause lasted long enough); bargeInConfirmed says when the speech over a spoken reply lasted long enough to interrupt it.
 * @param state - The state after the previous block; VOICE_ACTIVITY_START before the first one
 * @param rms - Root mean square of the block
 * @param threshold - Level that starts speech
 * @param blockMs - Length of the block in milliseconds
 * @param releaseFactor - Part of the threshold that keeps speech going; 1 while listening over a spoken reply, so every block
 * has to be above the raised threshold and an echo after a single peak never counts
 * @param pauseMs - Quiet time that ends a recording
 */
import { VoiceActivity } from '../constants/assistant-speech.constants';
import { VoiceActivityState } from '../models/speech/voice-activity-state.interface';

export const VOICE_ACTIVITY_START: VoiceActivityState = { heard: false, speechMs: 0, silentMs: 0 };

export function nextVoiceActivity(
  state: VoiceActivityState,
  rms: number,
  threshold: number,
  blockMs: number,
  releaseFactor: number = VoiceActivity.RELEASE_FACTOR,
): VoiceActivityState {
  if (rms > threshold) return { heard: true, speechMs: state.speechMs + blockMs, silentMs: 0 };
  if (state.heard && rms > threshold * releaseFactor) {
    return { heard: true, speechMs: state.speechMs > 0 ? state.speechMs + blockMs : 0, silentMs: 0 };
  }
  return { heard: state.heard, speechMs: 0, silentMs: state.heard ? state.silentMs + blockMs : 0 };
}

export function pauseEndsRecording(state: VoiceActivityState, pauseMs: number): boolean {
  return state.heard && state.silentMs >= pauseMs;
}

export function bargeInConfirmed(state: VoiceActivityState): boolean {
  return state.speechMs >= VoiceActivity.BARGE_IN_MIN_SPEECH_MS;
}
