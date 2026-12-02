// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The constraints of a microphone request: audio only, with echo cancellation and noise suppression and without automatic
 * gain (all three wishes, a browser without them still opens the microphone; with automatic gain the browser lifts the noise
 * of a pause until it no longer counts as silence) and voice isolation where the browser offers it (an advanced wish, ignored
 * elsewhere), with the chosen microphone when there is one (exact, so a missing microphone fails with OverconstrainedError
 * instead of silently using another one), else the system default. Echo cancellation keeps a spoken reply out of the
 * recording. stopTracks ends every track of a stream, which switches the microphone off.
 * @param deviceId - The id of the chosen microphone; null for the system default
 * @param stream - The stream to end
 */
import { VoiceIsolationConstraintSet } from './voice-isolation-constraint-set.interface';

const VOICE_ISOLATION: VoiceIsolationConstraintSet = { voiceIsolation: true };

export function audioConstraints(deviceId: string | null): MediaStreamConstraints {
  const voice: MediaTrackConstraints = { echoCancellation: true, noiseSuppression: true, autoGainControl: false, advanced: [VOICE_ISOLATION] };
  return { audio: deviceId === null ? voice : { ...voice, deviceId: { exact: deviceId } } };
}

export function stopTracks(stream: MediaStream): void {
  stream.getTracks().forEach((track) => track.stop());
}
