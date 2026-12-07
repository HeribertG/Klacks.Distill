// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Small helpers shared by the extension's pages: find a required element, send one command to the service worker and always get an
 * answer back (a missing or malformed answer becomes a general failure), and show or hide the one message line of a page.
 * @param root - The page
 * @param id - The id of a required element
 * @param chromeApi - The extension API (injected for tests)
 * @param message - The command for the service worker
 * @param line - The message line of the page
 * @param text - The text to show; null hides the line
 */
import { ANSWER_ERRORS } from '../shared/answer-errors.js';
import type { PageCommandAnswer } from '../shared/page-command-answer.interface.js';
import type { PageCommandMessage } from '../shared/page-command-message.interface.js';

const FAILED: PageCommandAnswer = { ok: false, error: ANSWER_ERRORS.failed };

export function required<T extends HTMLElement>(root: Document, id: string): T {
  const element = root.getElementById(id);
  if (element === null) throw new Error(`missing element ${id}`);
  return element as T;
}

export async function sendCommand(chromeApi: typeof chrome, message: PageCommandMessage): Promise<PageCommandAnswer> {
  try {
    const answer: unknown = await chromeApi.runtime.sendMessage(message);
    const valid = typeof answer === 'object' && answer !== null && typeof (answer as PageCommandAnswer).ok === 'boolean';
    return valid ? (answer as PageCommandAnswer) : FAILED;
  } catch {
    return FAILED;
  }
}

export function showMessage(line: HTMLElement, text: string | null): void {
  line.textContent = text ?? '';
  line.hidden = text === null;
}
