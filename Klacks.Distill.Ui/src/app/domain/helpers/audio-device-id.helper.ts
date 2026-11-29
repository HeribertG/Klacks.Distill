// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes the id of a microphone that may be kept in the browser: printable characters only, no blanks, at most 512
 * characters. Anything else gives null, so the store never holds free text.
 * @param value - A device id as the browser gave it, or what the store returned
 */
import { AudioDeviceId } from '../models/speech/audio-device-id.type';

const DEVICE_ID_PATTERN = /^[\x21-\x7E]{1,512}$/;

export function toAudioDeviceId(value: string | null): AudioDeviceId | null {
  return value !== null && DEVICE_ID_PATTERN.test(value) ? (value as AudioDeviceId) : null;
}
