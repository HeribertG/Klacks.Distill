// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Sorts the error of a failed microphone request by its name: NotAllowedError and SecurityError mean the page may not use
 * the microphone (blocked by the owner, the browser or the page policy); NotFoundError, DevicesNotFoundError and
 * OverconstrainedError mean there is no such microphone (none connected, or the chosen one is gone); anything else is a
 * failure to open it (for example NotReadableError, another program holds it).
 * @param error - The error the browser threw, of unknown shape
 */
import { MicrophoneFailure } from '../models/speech/microphone-failure.type';

const DENIED_NAMES: readonly string[] = ['NotAllowedError', 'SecurityError'];
const MISSING_NAMES: readonly string[] = ['NotFoundError', 'DevicesNotFoundError', 'OverconstrainedError'];

export function microphoneFailureOf(error: unknown): MicrophoneFailure {
  const name = typeof error === 'object' && error !== null && 'name' in error ? String((error as { name: unknown }).name) : '';
  if (DENIED_NAMES.includes(name)) return 'denied';
  return MISSING_NAMES.includes(name) ? 'no-device' : 'failed';
}
