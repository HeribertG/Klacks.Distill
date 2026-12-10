// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Routes a message to the service worker by who sent it. The paired Distill page may do exactly one thing: propose a note link to
 * open, as a known service key and an address; it learns only whether the extension opened the link itself. The extension's own
 * pages may send the page commands and always get an answer with a fixed word; only they can read the password of one login (for the
 * edit form), the Distill page never. Any other sender is ignored. Every handled page command
 * and every link the vault opened counts as use and renews the auto-lock time. Message fields are read one by one and checked for
 * their type; nothing else of a message is passed on.
 * @param chromeApi - The extension API (injected for tests)
 * @param lock - The auto-lock
 * @param vault - The vault operations
 * @param fills - Fills the active tab
 * @param open - Decides about a proposed link for the Distill tab that asked; true when the extension opened it
 * @param message - The message as received (untrusted)
 * @param sender - What the browser reports about the sender
 */
import type { EntryDraft } from '../shared/entry-draft.interface.js';
import { ANSWER_ERRORS } from '../shared/answer-errors.js';
import { MAX_SITE_ORIGINS, MAX_TARGET_URL_LENGTH } from '../shared/limits.js';
import { MESSAGE_TYPES } from '../shared/messages.js';
import type { OpenEntryAnswer } from '../shared/open-entry-answer.interface.js';
import type { PageCommandAnswer } from '../shared/page-command-answer.interface.js';
import { VAULT_SERVICE_KEYS } from '../shared/vault-service-keys.js';
import type { FillCoordinator } from './fill-coordinator.js';
import type { LockController } from './lock-controller.js';
import { classifySender } from './sender-classifier.js';
import { loadPairing } from './session-store.js';
import type { VaultService } from './vault-service.js';

const OK: PageCommandAnswer = { ok: true };
const INVALID: PageCommandAnswer = { ok: false, error: ANSWER_ERRORS.invalidMessage };
const UNKNOWN: PageCommandAnswer = { ok: false, error: ANSWER_ERRORS.unknownMessage };
const FAILED: PageCommandAnswer = { ok: false, error: ANSWER_ERRORS.failed };
const FILLED_OUTCOMES: readonly string[] = ['filled', 'username-only'];
const NOT_OPENED: OpenEntryAnswer = { handled: false };

function asRecord(message: unknown): Record<string, unknown> | null {
  return typeof message === 'object' && message !== null && !Array.isArray(message) ? (message as Record<string, unknown>) : null;
}

function text(message: Record<string, unknown>, field: string): string | null {
  const value = message[field];
  return typeof value === 'string' ? value : null;
}

function texts(message: Record<string, unknown>, field: string, maxCount: number): string[] | null {
  const value = message[field];
  if (!Array.isArray(value) || value.length > maxCount) return null;
  return value.every((item: unknown): item is string => typeof item === 'string') ? [...value] : null;
}

export class Router {
  private readonly pageCommands = new Map<string, (message: Record<string, unknown>) => Promise<PageCommandAnswer>>([
    [MESSAGE_TYPES.status, (message) => this.status(message)],
    [MESSAGE_TYPES.pair, (message) => this.pair(message)],
    [MESSAGE_TYPES.forget, () => this.vault.forget()],
    [MESSAGE_TYPES.unlock, (message) => this.withPassword(message, (password) => this.vault.unlock(password))],
    [MESSAGE_TYPES.lock, () => this.lockNow()],
    [MESSAGE_TYPES.createVault, (message) => this.withPassword(message, (password) => this.vault.createVault(password))],
    [MESSAGE_TYPES.changePassword, (message) => this.changePassword(message)],
    [MESSAGE_TYPES.listEntries, () => this.vault.listEntries()],
    [MESSAGE_TYPES.saveEntry, (message) => this.saveEntry(message)],
    [MESSAGE_TYPES.deleteEntry, (message) => this.deleteEntry(message)],
    [MESSAGE_TYPES.entryPassword, (message) => this.entryPassword(message)],
    [MESSAGE_TYPES.fillActiveTab, () => this.fillActiveTab()],
  ]);

  constructor(
    private readonly chromeApi: typeof chrome,
    private readonly lock: LockController,
    private readonly vault: VaultService,
    private readonly fills: FillCoordinator,
    private readonly open: (serviceKey: string, url: string, distillTabId: number) => Promise<boolean>,
  ) {}

  async handle(message: unknown, sender: chrome.runtime.MessageSender): Promise<PageCommandAnswer | OpenEntryAnswer | undefined> {
    const kind = classifySender(sender, await loadPairing(this.chromeApi), this.chromeApi.runtime.id);
    if (kind === 'extension-page') return this.fromExtensionPage(message);
    return kind === 'distill-page' ? this.fromDistillPage(message, sender.tab?.id) : undefined;
  }

  private async fromDistillPage(message: unknown, distillTabId: number | undefined): Promise<OpenEntryAnswer | undefined> {
    const record = asRecord(message);
    if (record === null || record['type'] !== MESSAGE_TYPES.openEntry) return undefined;
    const serviceKey = text(record, 'serviceKey');
    const url = text(record, 'url');
    const valid = serviceKey !== null && VAULT_SERVICE_KEYS.includes(serviceKey) && url !== null && url.length <= MAX_TARGET_URL_LENGTH;
    if (!valid || distillTabId === undefined) return NOT_OPENED;
    try {
      const handled = await this.open(serviceKey, url, distillTabId);
      if (handled) await this.lock.touch();
      return { handled };
    } catch {
      return NOT_OPENED;
    }
  }

  private async fromExtensionPage(message: unknown): Promise<PageCommandAnswer> {
    const record = asRecord(message);
    const type = record?.['type'];
    const command = typeof type === 'string' ? this.pageCommands.get(type) : undefined;
    if (record === null || command === undefined) return UNKNOWN;
    try {
      await this.lock.touch();
      return await command(record);
    } catch {
      return FAILED;
    }
  }

  private async status(message: Record<string, unknown>): Promise<PageCommandAnswer> {
    return { ok: true, status: await this.vault.status(message['refresh'] === true) };
  }

  private async pair(message: Record<string, unknown>): Promise<PageCommandAnswer> {
    const address = text(message, 'address');
    const code = text(message, 'code');
    const deviceName = text(message, 'deviceName');
    return address === null || code === null || deviceName === null ? INVALID : this.vault.pair(address, code, deviceName);
  }

  private async withPassword(
    message: Record<string, unknown>,
    command: (password: string) => Promise<PageCommandAnswer>,
  ): Promise<PageCommandAnswer> {
    const password = text(message, 'password');
    return password === null ? INVALID : command(password);
  }

  private async changePassword(message: Record<string, unknown>): Promise<PageCommandAnswer> {
    const oldPassword = text(message, 'oldPassword');
    const newPassword = text(message, 'newPassword');
    return oldPassword === null || newPassword === null ? INVALID : this.vault.changePassword(oldPassword, newPassword);
  }

  private async saveEntry(message: Record<string, unknown>): Promise<PageCommandAnswer> {
    const serviceKey = text(message, 'serviceKey');
    const loginUrl = text(message, 'loginUrl');
    const username = text(message, 'username');
    const password = text(message, 'password');
    const siteOrigins = texts(message, 'siteOrigins', MAX_SITE_ORIGINS);
    if (serviceKey === null || loginUrl === null || username === null || password === null || siteOrigins === null) return INVALID;
    const draft: EntryDraft = { serviceKey, loginUrl, username, password, siteOrigins };
    return this.vault.saveEntry(draft);
  }

  private async deleteEntry(message: Record<string, unknown>): Promise<PageCommandAnswer> {
    const entryId = text(message, 'entryId');
    return entryId === null ? INVALID : this.vault.deleteEntry(entryId);
  }

  private async entryPassword(message: Record<string, unknown>): Promise<PageCommandAnswer> {
    const entryId = text(message, 'entryId');
    return entryId === null ? INVALID : this.vault.entryPassword(entryId);
  }

  private async lockNow(): Promise<PageCommandAnswer> {
    await this.lock.lock();
    return OK;
  }

  private async fillActiveTab(): Promise<PageCommandAnswer> {
    const [tab] = await this.chromeApi.tabs.query({ active: true, lastFocusedWindow: true });
    if (tab === undefined) return { ok: false, outcome: 'refused' };
    const outcome = await this.fills.fillActiveTab(tab, (origin) => this.vault.findEntryByOrigin(origin));
    return { ok: FILLED_OUTCOMES.includes(outcome), outcome };
  }
}
