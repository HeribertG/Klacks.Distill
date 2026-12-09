// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The popup of the vault extension: the same state card as the manage page (state and its next step), the vault password field while
 * locked, and the commands as icons with tooltips (unlock, lock, fill this tab, open the manage page). It keeps no state of its own;
 * every command goes to the service worker and the state is read again afterwards. The password field is cleared as soon as its value
 * is sent.
 */
import { MESSAGE_TYPES } from '../shared/messages.js';
import { localize } from './localize.js';
import { required, sendCommand, showMessage } from './page-tools.js';
import { FAILED_TEXT_KEY, outcomeTextKey, POPUP_NEXT_TEXT_KEYS, STATE_TEXT_KEYS } from './page-texts.js';
import { unlockResultText } from './unlock-result.js';
import { vaultView } from './vault-view.js';

const EMPTY = '';

const stateCard = required<HTMLElement>(document, 'state-card');
const stateLine = required<HTMLElement>(document, 'state');
const nextStepLine = required<HTMLElement>(document, 'next-step');
const messageLine = required<HTMLElement>(document, 'message');
const unlockForm = required<HTMLFormElement>(document, 'unlock-form');
const passwordField = required<HTMLInputElement>(document, 'unlock-password');
const lockButton = required<HTMLButtonElement>(document, 'lock');
const fillButton = required<HTMLButtonElement>(document, 'fill-tab');
const manageButton = required<HTMLButtonElement>(document, 'manage');

async function refresh(): Promise<void> {
  const status = (await sendCommand(chrome, { type: MESSAGE_TYPES.status, refresh: true })).status;
  const view = status === undefined ? undefined : vaultView(status);
  stateCard.dataset['view'] = view ?? EMPTY;
  stateLine.textContent = view === undefined ? EMPTY : chrome.i18n.getMessage(STATE_TEXT_KEYS[view]);
  nextStepLine.textContent = view === undefined ? EMPTY : chrome.i18n.getMessage(POPUP_NEXT_TEXT_KEYS[view]);
  if (status === undefined) showMessage(messageLine, chrome.i18n.getMessage(FAILED_TEXT_KEY));
  unlockForm.hidden = view !== 'locked';
  lockButton.hidden = status?.state !== 'unlocked';
  fillButton.hidden = status?.state !== 'unlocked';
}

async function unlock(event: Event): Promise<void> {
  event.preventDefault();
  const password = passwordField.value;
  passwordField.value = EMPTY;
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
  showMessage(messageLine, chrome.i18n.getMessage(outcomeTextKey(answer.outcome)));
  await refresh();
}

localize(document, chrome);
unlockForm.addEventListener('submit', (event) => void unlock(event));
lockButton.addEventListener('click', () => void lock());
fillButton.addEventListener('click', () => void fillTab());
manageButton.addEventListener('click', () => void chrome.runtime.openOptionsPage());
void refresh();
