// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The text a page shows after an attempt to unlock: how long the key derivation took, how many seconds unlocking stays blocked after
 * too many wrong passwords, or the text of the refusal.
 * @param chromeApi - The extension API (injected for tests)
 * @param answer - The answer of the service worker to the unlock command
 */
import type { PageCommandAnswer } from '../shared/page-command-answer.interface.js';
import { errorTextKey } from './page-texts.js';

const MS_PER_SECOND = 1000;

export function unlockResultText(chromeApi: typeof chrome, answer: PageCommandAnswer): string {
  if (answer.ok) return chromeApi.i18n.getMessage('unlockDuration', [String(answer.durationMs ?? 0)]);
  const retryAfterMs = answer.retryAfterMs ?? 0;
  if (retryAfterMs > 0) return chromeApi.i18n.getMessage('unlockBackoff', [String(Math.ceil(retryAfterMs / MS_PER_SECOND))]);
  return chromeApi.i18n.getMessage(errorTextKey(answer.error));
}
