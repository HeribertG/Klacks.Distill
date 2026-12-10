// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The manage page of the vault extension: a state card at the top (not connected, no vault yet, locked or unlocked, each with its one
 * next step and, while unlocked, the lock icon), then three cards with a collapsed help each: the connection to Distill (pairing form
 * in steps, or the paired address with an unlink icon that asks inside the page first), the vault password (create, unlock, or the
 * change form under its own disclosure) and the logins (list with edit and delete, delete asks inside its row first; the form opens
 * only to add or edit and closes after saving). Errors go to the alert line, confirmations to the status line. It keeps no vault
 * state of its own: every command goes to the service worker and the state is read again afterwards. A host permission is asked for
 * inside the click, before anything is sent, for exactly the Distill host or exactly the login host. Editing a login asks the service
 * worker for its stored password and puts it, masked, into the password field (only while that form is still open for that login and
 * the field is still empty); the eye icon shows or masks it, and every closing of the form masks it again. Once the service, the
 * login address or the sites are changed, the filled-in stored password is taken out again (also when the change comes before the
 * stored password arrives, which then stays out, and also when the owner only edited it; a password typed into the emptied field
 * stays), so it never travels to another address unless the owner types it there. When the vault locks by itself (auto-lock, idle),
 * the page reads the state again and so clears the form. An empty password field keeps the stored one only while login address and
 * sites stay the same (the service worker decides). Every password field is cleared as soon as its value is sent, and the login form
 * with its password is cleared when it is cancelled or the vault is no longer unlocked. Texts from the server or the vault are set as
 * text.
 */
import { hostPattern, toDistillOrigin, toServiceOrigin } from '../origin/origin-rules.js';
import type { EntrySummary } from '../shared/entry-summary.interface.js';
import { MIN_VAULT_PASSWORD_LENGTH } from '../shared/limits.js';
import { LOGIN_PRESETS } from '../shared/login-presets.js';
import { MESSAGE_TYPES } from '../shared/messages.js';
import { SESSION_KEYS } from '../shared/storage-keys.js';
import type { PageCommandAnswer } from '../shared/page-command-answer.interface.js';
import type { PageCommandMessage } from '../shared/page-command-message.interface.js';
import { VAULT_SERVICE_KEYS } from '../shared/vault-service-keys.js';
import type { VaultStatus } from '../shared/vault-status.interface.js';
import { localize, setTooltip } from './localize.js';
import { required, sendCommand, showMessage } from './page-tools.js';
import {
  errorTextKey,
  FAILED_TEXT_KEY,
  MANAGE_NEXT_TEXT_KEYS,
  MANAGE_TEXT_KEYS,
  SERVICE_TEXT_PREFIX,
  STATE_TEXT_KEYS,
} from './page-texts.js';
import { unlockResultText } from './unlock-result.js';
import { vaultView } from './vault-view.js';

const EMPTY = '';
const LINE_BREAK = '\n';
const TEXT_INPUT = 'text';
const PASSWORD_INPUT = 'password';
const PRESSED = 'aria-pressed';
const SESSION_AREA = 'session';
const EDIT_SELECTOR = '[data-action="edit"]';
const DELETE_SELECTOR = '[data-action="delete"]';
const DELETE_YES_SELECTOR = '[data-action="delete-yes"]';
const DELETE_NO_SELECTOR = '[data-action="delete-no"]';
const SERVICE_PART = '[data-part="service"]';
const LOGIN_PART = '[data-part="login"]';
const USERNAME_PART = '[data-part="username"]';
const CONFIRM_PART = '[data-part="confirm"]';
const QUESTION_PART = '[data-part="question"]';

const stateCard = required<HTMLElement>(document, 'state-card');
const stateLine = required<HTMLElement>(document, 'state');
const nextStepLine = required<HTMLElement>(document, 'next-step');
const messageLine = required<HTMLElement>(document, 'message');
const noticeLine = required<HTMLElement>(document, 'notice');
const pairedLine = required<HTMLElement>(document, 'paired');
const pairedAddress = required<HTMLElement>(document, 'paired-address');
const forgetButton = required<HTMLButtonElement>(document, 'forget');
const forgetConfirm = required<HTMLElement>(document, 'forget-confirm');
const forgetYes = required<HTMLButtonElement>(document, 'forget-yes');
const forgetNo = required<HTMLButtonElement>(document, 'forget-no');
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
const changeDetails = required<HTMLDetailsElement>(document, 'change-details');
const changeForm = required<HTMLFormElement>(document, 'change-form');
const changeOld = required<HTMLInputElement>(document, 'change-old');
const changeNew = required<HTMLInputElement>(document, 'change-new');
const changeRepeat = required<HTMLInputElement>(document, 'change-repeat');
const lockButton = required<HTMLButtonElement>(document, 'lock');
const entriesSection = required<HTMLElement>(document, 'entries');
const addEntryButton = required<HTMLButtonElement>(document, 'add-entry');
const entriesEmpty = required<HTMLElement>(document, 'entries-empty');
const entryList = required<HTMLElement>(document, 'entry-list');
const entryRow = required<HTMLTemplateElement>(document, 'entry-row');
const entryForm = required<HTMLFormElement>(document, 'entry-form');
const cancelEntryButton = required<HTMLButtonElement>(document, 'cancel-entry');
const entryFormTitle = required<HTMLElement>(document, 'entry-form-title');
const serviceField = required<HTMLSelectElement>(document, 'entry-service');
const loginUrlField = required<HTMLInputElement>(document, 'entry-login-url');
const sitesField = required<HTMLTextAreaElement>(document, 'entry-sites');
const usernameField = required<HTMLInputElement>(document, 'entry-username');
const entryPassword = required<HTMLInputElement>(document, 'entry-password');
const revealButton = required<HTMLButtonElement>(document, 'entry-password-reveal');

let currentEntries: readonly EntrySummary[] = [];
let entryFormOpening = 0;
let passwordFromVault = false;
let targetChanged = false;

function text(key: string, substitutions?: string[]): string {
  return chrome.i18n.getMessage(key, substitutions);
}

function say(key: string | null): void {
  showMessage(noticeLine, null);
  showMessage(messageLine, key === null ? null : text(key));
}

function notify(notice: string): void {
  showMessage(messageLine, null);
  showMessage(noticeLine, notice);
}

function sayAnswer(answer: PageCommandAnswer, done?: string): void {
  if (!answer.ok) return say(errorTextKey(answer.error));
  if (done === undefined) return say(null);
  notify(done);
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

function reveal(shown: boolean): void {
  entryPassword.type = shown ? TEXT_INPUT : PASSWORD_INPUT;
  revealButton.setAttribute(PRESSED, String(shown));
  setTooltip(revealButton, text(shown ? MANAGE_TEXT_KEYS.hidePassword : MANAGE_TEXT_KEYS.showPassword));
}

function closeEntryForm(): void {
  entryFormOpening += 1;
  passwordFromVault = false;
  targetChanged = false;
  reveal(false);
  entryPassword.value = EMPTY;
  usernameField.value = EMPTY;
  sitesField.value = EMPTY;
  loginUrlField.value = EMPTY;
  serviceField.replaceChildren();
  entryForm.hidden = true;
}

function addEntry(): void {
  closeEntryForm();
  offerServices(unusedServices(currentEntries), EMPTY);
  suggestLoginUrl();
  entryFormTitle.textContent = text(MANAGE_TEXT_KEYS.addEntry);
  entryForm.hidden = false;
  serviceField.focus();
}

function edit(entry: EntrySummary): void {
  closeEntryForm();
  offerServices([entry.serviceKey, ...unusedServices(currentEntries)], entry.serviceKey);
  loginUrlField.value = entry.loginUrl ?? EMPTY;
  sitesField.value = (entry.siteOrigins ?? []).filter((origin) => origin !== entry.loginOrigin).join(LINE_BREAK);
  usernameField.value = entry.username ?? EMPTY;
  suggestLoginUrl();
  entryFormTitle.textContent = text(MANAGE_TEXT_KEYS.editEntry, [serviceLabel(entry.serviceKey)]);
  entryForm.hidden = false;
  usernameField.focus();
  void fillStoredPassword(entry.id, entryFormOpening);
}

async function fillStoredPassword(entryId: string, opening: number): Promise<void> {
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.entryPassword, entryId });
  const stillThisForm = opening === entryFormOpening && !entryForm.hidden;
  if (!stillThisForm || targetChanged || !answer.ok || typeof answer.password !== 'string' || entryPassword.value !== EMPTY) return;
  entryPassword.value = answer.password;
  passwordFromVault = true;
}

function dropFilledPasswordOnNewTarget(): void {
  targetChanged = true;
  if (passwordFromVault) entryPassword.value = EMPTY;
  passwordFromVault = false;
}

function refreshWhenLocked(changes: Record<string, chrome.storage.StorageChange>, areaName: string): void {
  const unlocked = changes[SESSION_KEYS.unlocked];
  if (areaName === SESSION_AREA && unlocked !== undefined && unlocked.newValue === undefined) void refresh();
}

async function remove(entry: EntrySummary): Promise<void> {
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.deleteEntry, entryId: entry.id });
  await refresh();
  sayAnswer(answer, text(MANAGE_TEXT_KEYS.entryDeleted, [serviceLabel(entry.serviceKey)]));
}

function entryElement(entry: EntrySummary): DocumentFragment {
  const row = entryRow.content.cloneNode(true) as DocumentFragment;
  localize(row, chrome);
  part(row, SERVICE_PART).textContent = serviceLabel(entry.serviceKey);
  part(row, LOGIN_PART).textContent = entry.loginUrl ?? text(MANAGE_TEXT_KEYS.entryUnreadable);
  part(row, USERNAME_PART).textContent = entry.username ?? EMPTY;
  part(row, QUESTION_PART).textContent = text(MANAGE_TEXT_KEYS.deleteQuestion, [serviceLabel(entry.serviceKey)]);
  const confirm = part(row, CONFIRM_PART);
  part(row, EDIT_SELECTOR).addEventListener('click', () => edit(entry));
  part(row, DELETE_SELECTOR).addEventListener('click', () => {
    confirm.hidden = false;
  });
  part(row, DELETE_NO_SELECTOR).addEventListener('click', () => {
    confirm.hidden = true;
  });
  part(row, DELETE_YES_SELECTOR).addEventListener('click', () => void remove(entry));
  return row;
}

function showEntries(entries: readonly EntrySummary[]): void {
  currentEntries = entries;
  entryList.replaceChildren(...entries.map(entryElement));
  entriesEmpty.hidden = entries.length > 0;
  addEntryButton.hidden = unusedServices(entries).length === 0;
}

function show(status: VaultStatus | undefined): void {
  const view = status === undefined ? undefined : vaultView(status);
  const unlocked = view === 'unlocked';
  stateCard.dataset['view'] = view ?? EMPTY;
  stateLine.textContent = view === undefined ? EMPTY : text(STATE_TEXT_KEYS[view]);
  nextStepLine.textContent = view === undefined ? EMPTY : text(MANAGE_NEXT_TEXT_KEYS[view]);
  pairedAddress.textContent = status?.distillOrigin ?? EMPTY;
  pairedLine.hidden = status === undefined || status.distillOrigin === null;
  forgetConfirm.hidden = true;
  pairForm.hidden = view !== 'unpaired' && view !== 'pairing-invalid';
  passwordSection.hidden = view !== 'no-vault' && view !== 'locked' && !unlocked;
  createForm.hidden = view !== 'no-vault';
  unlockForm.hidden = view !== 'locked';
  changeDetails.hidden = !unlocked;
  lockButton.hidden = !unlocked;
  entriesSection.hidden = !unlocked;
  if (view === 'pairing-invalid' && addressField.value === EMPTY) addressField.value = status?.distillOrigin ?? EMPTY;
  if (!unlocked) {
    changeDetails.open = false;
    changeOld.value = EMPTY;
    changeNew.value = EMPTY;
    changeRepeat.value = EMPTY;
    closeEntryForm();
    showEntries([]);
  }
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
  await refresh();
  sayAnswer(answer, text(MANAGE_TEXT_KEYS.paired));
}

async function forget(): Promise<void> {
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.forget });
  await refresh();
  sayAnswer(answer, text(MANAGE_TEXT_KEYS.forgotten));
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
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.createVault, password });
  await refresh();
  sayAnswer(answer, text(MANAGE_TEXT_KEYS.vaultCreated));
}

async function unlock(event: Event): Promise<void> {
  event.preventDefault();
  const password = unlockPassword.value;
  unlockPassword.value = EMPTY;
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.unlock, password });
  await refresh();
  const result = unlockResultText(chrome, answer);
  if (answer.ok) notify(result);
  else {
    showMessage(noticeLine, null);
    showMessage(messageLine, result);
  }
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
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.changePassword, oldPassword, newPassword });
  if (answer.ok) changeDetails.open = false;
  await refresh();
  sayAnswer(answer, text(MANAGE_TEXT_KEYS.passwordChanged));
}

async function lock(): Promise<void> {
  const answer = await sendCommand(chrome, { type: MESSAGE_TYPES.lock });
  await refresh();
  sayAnswer(answer, text(MANAGE_TEXT_KEYS.locked));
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
  const serviceKey = serviceField.value;
  const message: PageCommandMessage = {
    type: MESSAGE_TYPES.saveEntry,
    serviceKey,
    loginUrl,
    username: usernameField.value,
    password: entryPassword.value,
    siteOrigins,
  };
  const answer = await grantThenSend(loginOrigin, message);
  if (answer === null) return;
  if (answer.ok) closeEntryForm();
  await refresh();
  sayAnswer(answer, text(MANAGE_TEXT_KEYS.entrySaved, [serviceLabel(serviceKey)]));
}

localize(document, chrome);
pairForm.addEventListener('submit', (event) => void pair(event));
forgetButton.addEventListener('click', () => {
  forgetConfirm.hidden = false;
});
forgetNo.addEventListener('click', () => {
  forgetConfirm.hidden = true;
});
forgetYes.addEventListener('click', () => void forget());
createForm.addEventListener('submit', (event) => void createVault(event));
unlockForm.addEventListener('submit', (event) => void unlock(event));
changeForm.addEventListener('submit', (event) => void changePassword(event));
lockButton.addEventListener('click', () => void lock());
addEntryButton.addEventListener('click', addEntry);
entryForm.addEventListener('submit', (event) => void saveEntry(event));
cancelEntryButton.addEventListener('click', closeEntryForm);
revealButton.addEventListener('click', () => reveal(entryPassword.type === PASSWORD_INPUT));
chrome.storage.onChanged.addListener(refreshWhenLocked);
entryPassword.addEventListener('input', () => {
  if (entryPassword.value === EMPTY) passwordFromVault = false;
});
loginUrlField.addEventListener('input', dropFilledPasswordOnNewTarget);
sitesField.addEventListener('input', dropFilledPasswordOnNewTarget);
serviceField.addEventListener('change', () => {
  dropFilledPasswordOnNewTarget();
  suggestLoginUrl();
});
void refresh();
