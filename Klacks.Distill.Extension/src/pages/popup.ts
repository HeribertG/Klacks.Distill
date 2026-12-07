// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The popup of the vault extension: one state line, the vault password field while locked, and the commands as icons with tooltips
 * (unlock, lock, fill this tab, open the manage page). It keeps no state of its own; every command goes to the service worker and the
 * state is read again afterwards. The password field is cleared as soon as its value is sent.
 */
import { MESSAGE_TYPES } from '../shared/messages.js';
import { localize } from './localize.js';
import { required, sendCommand, showMessage } from './page-tools.js';
import { FAILED_TEXT_KEY, STATE_TEXT_KEYS } from './page-texts.js';
import { unlockResultText } from './unlock-result.js';

const FILLED_OUTCOMES: readonly string[] = ['filled', 'username-only'];
const NO_PASSWORD = '';

const stateLine = required<HTMLElement>(document, 'state');
const messageLine = required<HTMLElement>(document, 'message');
const unlockForm = required<HTMLFormElement>(document, 'unlock-form');
const passwordField = required<HTMLInputElement>(document, 'unlock-password');
const lockButton = required<HTMLButtonElement>(document, 'lock');
const fillButton = required<HTMLButtonElement>(document, 'fill-tab');
const manageButton = required<HTMLButtonElement>(document, 'manage');

async function refresh(): Promise<void> {
  const status = (await sendCommand(chrome, { type: MESSAGE_TYPES.status, refresh: true })).status;
  stateLine.textContent = status === undefined ? '' : chrome.i18n.getMessage(STATE_TEXT_KEYS[status.state]);
  if (status === undefined) showMessage(messageLine, chrome.i18n.getMessage(FAILED_TEXT_KEY));
  unlockForm.hidden = status?.state !== 'locked' || status.initialized === false;
  lockButton.hidden = status?.state !== 'unlocked';
  fillButton.hidden = status?.state !== 'unlocked';
}

async function unlock(event: Event): Promise<void> {
  event.preventDefault();
  const password = passwordField.value;
  passwordField.value = NO_PASSWORD;
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.unlock, password });
  showMessage(messageLine, unlockResultText(chrome, answer));
  await refresh();
}

async function lock(): Promise<void> {
  await sendCommand(chrome, { type: MESSAGE_TYPES.lock });
  showMessage(messageLine, null);
  await refresh();
}

async function fillTab(): Promise<void> {
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.fillActiveTab });
  const filled = answer.outcome !== undefined && FILLED_OUTCOMES.includes(answer.outcome);
  showMessage(messageLine, chrome.i18n.getMessage(filled ? 'badgeFilled' : answer.outcome === 'locked' ? 'badgeLocked' : 'badgeRefused'));
  await refresh();
}

localize(document, chrome);
unlockForm.addEventListener('submit', (event) => void unlock(event));
lockButton.addEventListener('click', () => void lock());
fillButton.addEventListener('click', () => void fillTab());
manageButton.addEventListener('click', () => void chrome.runtime.openOptionsPage());
void refresh();
