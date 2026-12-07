// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The manage page of the vault extension, in three parts: the connection to Distill (address, pairing code, device name), the vault
 * password (create, unlock, change, lock) and the logins (list, add, edit, delete). It keeps no vault state of its own: every command
 * goes to the service worker and the state is read again afterwards. A host permission is asked for inside the click, before anything
 * is sent, for exactly the Distill host or exactly the login host. A stored password is never shown; an empty password field keeps
 * the stored one only while login address and sites stay the same (the service worker decides). Every password field is cleared as
 * soon as its value is sent. Texts from the server or the vault are set as text.
 */
import { hostPattern, toDistillOrigin, toServiceOrigin } from '../origin/origin-rules.js';
import type { EntrySummary } from '../shared/entry-summary.interface.js';
import { MIN_VAULT_PASSWORD_LENGTH } from '../shared/limits.js';
import { LOGIN_PRESETS } from '../shared/login-presets.js';
import { MESSAGE_TYPES } from '../shared/messages.js';
import type { PageCommandAnswer } from '../shared/page-command-answer.interface.js';
import type { PageCommandMessage } from '../shared/page-command-message.interface.js';
import { VAULT_SERVICE_KEYS } from '../shared/vault-service-keys.js';
import type { VaultStatus } from '../shared/vault-status.interface.js';
import { localize, setTooltip } from './localize.js';
import { required, sendCommand, showMessage } from './page-tools.js';
import { errorTextKey, FAILED_TEXT_KEY, SERVICE_TEXT_PREFIX, STATE_TEXT_KEYS } from './page-texts.js';
import { unlockResultText } from './unlock-result.js';

const EMPTY = '';
const LINE_BREAK = '\n';
const ARMED_ATTRIBUTE = 'data-armed';
const ARMED = 'true';
const EDIT_SELECTOR = '[data-action="edit"]';
const DELETE_SELECTOR = '[data-action="delete"]';
const SERVICE_PART = '[data-part="service"]';
const ORIGIN_PART = '[data-part="origin"]';
const USERNAME_PART = '[data-part="username"]';

const stateLine = required<HTMLElement>(document, 'state');
const messageLine = required<HTMLElement>(document, 'message');
const pairedLine = required<HTMLElement>(document, 'paired');
const pairedAddress = required<HTMLElement>(document, 'paired-address');
const forgetButton = required<HTMLButtonElement>(document, 'forget');
const pairForm = required<HTMLFormElement>(document, 'pair-form');
const addressField = required<HTMLInputElement>(document, 'distill-address');
const codeField = required<HTMLInputElement>(document, 'pairing-code');
const deviceNameField = required<HTMLInputElement>(document, 'device-name');
const passwordSection = required<HTMLElement>(document, 'vault-password');
const createForm = required<HTMLFormElement>(document, 'create-form');
const createPassword = required<HTMLInputElement>(document, 'create-password');
const createRepeat = required<HTMLInputElement>(document, 'create-repeat');
const unlockForm = required<HTMLFormElement>(document, 'unlock-form');
const unlockPassword = required<HTMLInputElement>(document, 'unlock-password');
const changeForm = required<HTMLFormElement>(document, 'change-form');
const changeOld = required<HTMLInputElement>(document, 'change-old');
const changeNew = required<HTMLInputElement>(document, 'change-new');
const changeRepeat = required<HTMLInputElement>(document, 'change-repeat');
const lockButton = required<HTMLButtonElement>(document, 'lock');
const entriesSection = required<HTMLElement>(document, 'entries');
const entryList = required<HTMLElement>(document, 'entry-list');
const entryRow = required<HTMLTemplateElement>(document, 'entry-row');
const entryForm = required<HTMLFormElement>(document, 'entry-form');
const serviceField = required<HTMLSelectElement>(document, 'entry-service');
const loginUrlField = required<HTMLInputElement>(document, 'entry-login-url');
const sitesField = required<HTMLTextAreaElement>(document, 'entry-sites');
const usernameField = required<HTMLInputElement>(document, 'entry-username');
const entryPassword = required<HTMLInputElement>(document, 'entry-password');

function text(key: string): string {
  return chrome.i18n.getMessage(key);
}

function say(key: string | null): void {
  showMessage(messageLine, key === null ? null : text(key));
}

function sayAnswer(answer: PageCommandAnswer): void {
  say(answer.ok ? null : errorTextKey(answer.error));
}

function serviceLabel(serviceKey: string): string {
  return text(`${SERVICE_TEXT_PREFIX}${serviceKey}`);
}

function part(row: ParentNode, selector: string): HTMLElement {
  const found = row.querySelector<HTMLElement>(selector);
  if (found === null) throw new Error(`missing part ${selector}`);
  return found;
}

function suggestLoginUrl(): void {
  const current = loginUrlField.value.trim();
  if (current === EMPTY || Object.values(LOGIN_PRESETS).includes(current)) {
    loginUrlField.value = Object.hasOwn(LOGIN_PRESETS, serviceField.value) ? (LOGIN_PRESETS[serviceField.value] ?? EMPTY) : EMPTY;
  }
}

function offerServices(serviceKeys: readonly string[], selected: string): void {
  const options = serviceKeys.map((serviceKey) => new Option(serviceLabel(serviceKey), serviceKey));
  serviceField.replaceChildren(...options);
  if (serviceKeys.includes(selected)) serviceField.value = selected;
}

function unusedServices(entries: readonly EntrySummary[]): string[] {
  return VAULT_SERVICE_KEYS.filter((serviceKey) => !entries.some((entry) => entry.serviceKey === serviceKey));
}

function edit(entry: EntrySummary, entries: readonly EntrySummary[]): void {
  offerServices([entry.serviceKey, ...unusedServices(entries)], entry.serviceKey);
  loginUrlField.value = entry.loginUrl ?? EMPTY;
  sitesField.value = (entry.siteOrigins ?? []).filter((origin) => origin !== entry.loginOrigin).join(LINE_BREAK);
  usernameField.value = entry.username ?? EMPTY;
  entryPassword.value = EMPTY;
  suggestLoginUrl();
  usernameField.focus();
}

async function remove(button: HTMLElement, entryId: string): Promise<void> {
  if (button.getAttribute(ARMED_ATTRIBUTE) !== ARMED) {
    button.setAttribute(ARMED_ATTRIBUTE, ARMED);
    setTooltip(button, text('deleteConfirm'));
    return;
  }
  sayAnswer(await sendCommand(chrome, { type: MESSAGE_TYPES.deleteEntry, entryId }));
  await refresh();
}

function showEntries(entries: readonly EntrySummary[]): void {
  const rows = entries.map((entry) => {
    const row = entryRow.content.cloneNode(true) as DocumentFragment;
    localize(row, chrome);
    part(row, SERVICE_PART).textContent = serviceLabel(entry.serviceKey);
    part(row, ORIGIN_PART).textContent = entry.loginOrigin ?? text('entryUnreadable');
    part(row, USERNAME_PART).textContent = entry.username ?? EMPTY;
    part(row, EDIT_SELECTOR).addEventListener('click', () => edit(entry, entries));
    const deleteButton = part(row, DELETE_SELECTOR);
    deleteButton.addEventListener('click', () => void remove(deleteButton, entry.id));
    return row;
  });
  entryList.replaceChildren(...rows);
  const selected = serviceField.value;
  const unused = unusedServices(entries);
  offerServices(selected === EMPTY || unused.includes(selected) ? unused : [selected, ...unused], selected);
  suggestLoginUrl();
}

function show(status: VaultStatus | undefined): void {
  const state = status?.state;
  const paired = state === 'locked' || state === 'unlocked';
  stateLine.textContent = state === undefined ? EMPTY : text(STATE_TEXT_KEYS[state]);
  pairedAddress.textContent = status?.distillOrigin ?? EMPTY;
  pairedLine.hidden = status === undefined || status.distillOrigin === null;
  pairForm.hidden = state !== 'unpaired' && state !== 'pairing-invalid';
  passwordSection.hidden = !paired;
  createForm.hidden = state !== 'locked' || status?.initialized !== false;
  unlockForm.hidden = state !== 'locked' || status?.initialized === false;
  changeForm.hidden = state !== 'unlocked';
  entriesSection.hidden = state !== 'unlocked';
  if (state === 'pairing-invalid' && addressField.value === EMPTY) addressField.value = status?.distillOrigin ?? EMPTY;
  if (state !== 'unlocked') entryPassword.value = EMPTY;
}

async function refresh(): Promise<void> {
  const status = (await sendCommand(chrome, { type: MESSAGE_TYPES.status, refresh: true })).status;
  show(status);
  if (status === undefined) say(FAILED_TEXT_KEY);
  if (status?.state !== 'unlocked') return;
  const listed = await sendCommand(chrome, { type: MESSAGE_TYPES.listEntries });
  if (!listed.ok) sayAnswer(listed);
  showEntries(listed.entries ?? []);
}

async function grantThenSend(origin: string, message: PageCommandMessage): Promise<PageCommandAnswer | null> {
  let granted: boolean;
  try {
    granted = await chrome.permissions.request({ origins: [hostPattern(origin)] });
  } catch {
    granted = false;
  }
  if (!granted) {
    say('errorPermission');
    return null;
  }
  return sendCommand(chrome, message);
}

async function pair(event: Event): Promise<void> {
  event.preventDefault();
  const address = toDistillOrigin(addressField.value.trim());
  if (address === null) return say('errorAddress');
  const message = { type: MESSAGE_TYPES.pair, address, code: codeField.value.trim(), deviceName: deviceNameField.value.trim() };
  const answer = await grantThenSend(address, message);
  if (answer === null) return;
  codeField.value = EMPTY;
  sayAnswer(answer);
  await refresh();
}

async function forget(): Promise<void> {
  sayAnswer(await sendCommand(chrome, { type: MESSAGE_TYPES.forget }));
  await refresh();
}

function newPasswordProblem(password: string, repeat: string): string | null {
  if (password.length < MIN_VAULT_PASSWORD_LENGTH) return 'passwordTooShort';
  return password === repeat ? null : 'passwordMismatch';
}

async function createVault(event: Event): Promise<void> {
  event.preventDefault();
  const password = createPassword.value;
  const problem = newPasswordProblem(password, createRepeat.value);
  if (problem !== null) return say(problem);
  createPassword.value = EMPTY;
  createRepeat.value = EMPTY;
  sayAnswer(await sendCommand(chrome, { type: MESSAGE_TYPES.createVault, password }));
  await refresh();
}

async function unlock(event: Event): Promise<void> {
  event.preventDefault();
  const password = unlockPassword.value;
  unlockPassword.value = EMPTY;
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.unlock, password });
  await refresh();
  showMessage(messageLine, unlockResultText(chrome, answer));
}

async function changePassword(event: Event): Promise<void> {
  event.preventDefault();
  const oldPassword = changeOld.value;
  const newPassword = changeNew.value;
  const problem = newPasswordProblem(newPassword, changeRepeat.value);
  if (problem !== null) return say(problem);
  changeOld.value = EMPTY;
  changeNew.value = EMPTY;
  changeRepeat.value = EMPTY;
  sayAnswer(await sendCommand(chrome, { type: MESSAGE_TYPES.changePassword, oldPassword, newPassword }));
  await refresh();
}

async function lock(): Promise<void> {
  sayAnswer(await sendCommand(chrome, { type: MESSAGE_TYPES.lock }));
  await refresh();
}

async function saveEntry(event: Event): Promise<void> {
  event.preventDefault();
  const loginUrl = loginUrlField.value.trim();
  const loginOrigin = toServiceOrigin(loginUrl);
  if (loginOrigin === null) return say('errorAddress');
  const siteOrigins = sitesField.value
    .split(LINE_BREAK)
    .map((line) => line.trim())
    .filter((line) => line !== EMPTY);
  const message: PageCommandMessage = {
    type: MESSAGE_TYPES.saveEntry,
    serviceKey: serviceField.value,
    loginUrl,
    username: usernameField.value,
    password: entryPassword.value,
    siteOrigins,
  };
  const answer = await grantThenSend(loginOrigin, message);
  if (answer === null) return;
  if (answer.ok) {
    entryPassword.value = EMPTY;
    usernameField.value = EMPTY;
    sitesField.value = EMPTY;
    loginUrlField.value = EMPTY;
    serviceField.replaceChildren();
  }
  await refresh();
  sayAnswer(answer);
}

localize(document, chrome);
pairForm.addEventListener('submit', (event) => void pair(event));
forgetButton.addEventListener('click', () => void forget());
createForm.addEventListener('submit', (event) => void createVault(event));
unlockForm.addEventListener('submit', (event) => void unlock(event));
changeForm.addEventListener('submit', (event) => void changePassword(event));
lockButton.addEventListener('click', () => void lock());
entryForm.addEventListener('submit', (event) => void saveEntry(event));
serviceField.addEventListener('change', suggestLoginUrl);
void refresh();
