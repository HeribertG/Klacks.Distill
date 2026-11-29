// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The constraints of a microphone request: audio only, with the chosen microphone when there is one (exact, so a missing
 * microphone fails with OverconstrainedError instead of silently using another one), else the system default.
 * stopTracks ends every track of a stream, which switches the microphone off.
 * @param deviceId - The id of the chosen microphone; null for the system default
 * @param stream - The stream to end
 */
export function audioConstraints(deviceId: string | null): MediaStreamConstraints {
  return { audio: deviceId === null ? true : { deviceId: { exact: deviceId } } };
}

export function stopTracks(stream: MediaStream): void {
  stream.getTracks().forEach((track) => track.stop());
}
