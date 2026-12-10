// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The vault operations behind the extension's pages: pairing with Distill, creating and changing the vault password, unlocking with
 * a back-off, saving, listing and deleting logins, and decrypting one login for a fill. All encryption happens here, in the browser;
 * the server only ever receives ciphertext and the wrapped key. Before any entry is read or written the unlocked session is compared
 * with the server's vault id and key version; if they differ (vault deleted, password changed elsewhere) the vault locks and nothing is
 * encrypted or uploaded, and after every answer of the server the unlocked key is read again and must still be the same. Attempts to
 * unlock or to change the password run one at a time, so each wrong password is counted before the next attempt is looked at. A stored
 * password stays with its login address and sites: an empty password field keeps it only while both are unchanged. A refused device
 * token marks the pairing as refused. Answers carry fixed words, never a secret, with one exception: the password of one login, read
 * by id for the manage page's edit form (the router accepts that command only from the extension's own pages). When "fill this tab" finds no login for a page, the
 * reason goes to the service worker console: the vault could not be opened (with its refusal word), or how many entries there are,
 * how many could be read and their login origins, never a user name or a password.
 * @param chromeApi - The extension API (injected for tests)
 * @param lock - Keeps the unlocked vault key in session storage
 * @param backoff - Slows down wrong vault passwords
 * @param connect - Builds the device API client for a Distill origin and a device token (null while pairing)
 * @param kdfIterations - The key derivation cost for a new or changed vault password
 * @param now - The current time in milliseconds (injected for tests)
 */
import type { DeviceVaultEntry } from '../api/device-vault-entry.interface.js';
import type { DeviceVaultView } from '../api/device-vault-view.interface.js';
import { VaultApiError } from '../api/vault-api-error.js';
import type { VaultApiPort } from '../api/vault-api-port.interface.js';
import { fromBase64, toBase64 } from '../crypto/base64.js';
import { encodeEntry } from '../crypto/entry-plaintext.js';
import type { EntrySecret } from '../crypto/entry-secret.interface.js';
import { VaultCryptoError } from '../crypto/vault-crypto-error.js';
import { createVault, decryptEntry, encryptEntry, rewrapVault, unlockVault } from '../crypto/vault-crypto.js';
import { hostPattern, toDistillOrigin, toServiceOrigin } from '../origin/origin-rules.js';
import { ANSWER_ERRORS } from '../shared/answer-errors.js';
import type { EntryDraft } from '../shared/entry-draft.interface.js';
import type { EntrySummary } from '../shared/entry-summary.interface.js';
import { isGuid } from '../shared/guid.js';
import {
  KDF_DEFAULT_ITERATIONS,
  MAX_DEVICE_NAME_LENGTH,
  MAX_PAIRING_CODE_INPUT_LENGTH,
  MAX_PASSWORD_LENGTH,
  MAX_SITE_ORIGINS,
  MAX_USERNAME_LENGTH,
  MIN_VAULT_PASSWORD_LENGTH,
} from '../shared/limits.js';
import type { PageCommandAnswer } from '../shared/page-command-answer.interface.js';
import type { VaultStatus } from '../shared/vault-status.interface.js';
import { VAULT_SERVICE_KEYS } from '../shared/vault-service-keys.js';
import { logFillReason } from './fill-log.js';
import type { LockController } from './lock-controller.js';
import type { OpenVault } from './open-vault.interface.js';
import type { SecretLookup } from './secret-lookup.type.js';
import { clearPairing, loadPairing, markPairingInvalid, savePairing } from './session-store.js';
import type { UnlockBackoff } from './unlock-backoff.js';
import type { UnlockedSession } from './unlocked-session.interface.js';

const CONTENT_SCRIPT_ID = 'distill-page';
const CONTENT_SCRIPT_FILE = 'content/distill-page.js';
const CONTENT_SCRIPT_RUN_AT = 'document_idle';
const NO_PASSWORD = '';
const VAULT_NOT_OPEN = 'vault-not-open';
const NO_ENTRY_FOR_ORIGIN = 'no-entry';
const ORIGIN_SEPARATOR = ', ';
const NONE = '-';
const NOT_STORED = 0;
const OK: PageCommandAnswer = { ok: true };
const SECRET_LOCKED: SecretLookup = { status: 'locked' };
const SECRET_REFUSED: SecretLookup = { status: 'refused' };

function fail(error: string): PageCommandAnswer {
  return { ok: false, error };
}

function describeEntries(count: number, readableOrigins: readonly string[]): string {
  return `entries ${count}, readable ${readableOrigins.length}, login origins ${readableOrigins.join(ORIGIN_SEPARATOR) || NONE}`;
}

function isStale(session: UnlockedSession, view: DeviceVaultView): boolean {
  return session.vaultId !== view.vaultId || session.keyVersion !== view.keyVersion;
}

function isConflict(error: unknown): boolean {
  return error instanceof VaultApiError && error.code === 'conflict';
}

function siteOriginsOf(draft: EntryDraft): string[] | null {
  const origins = [draft.loginUrl, ...draft.siteOrigins].map(toServiceOrigin);
  const unique = [...new Set(origins)];
  return unique.every((origin): origin is string => origin !== null) && unique.length <= MAX_SITE_ORIGINS ? unique : null;
}

function hasSameTarget(previous: EntrySecret, loginUrl: string, siteOrigins: readonly string[]): boolean {
  return (
    previous.loginUrl === loginUrl &&
    previous.siteOrigins.length === siteOrigins.length &&
    siteOrigins.every((origin) => previous.siteOrigins.includes(origin))
  );
}

function fitsOneEntry(secret: EntrySecret): boolean {
  try {
    return encodeEntry(secret).length > 0;
  } catch {
    return false;
  }
}

function isValidDraft(draft: EntryDraft): boolean {
  return (
    VAULT_SERVICE_KEYS.includes(draft.serviceKey) &&
    siteOriginsOf(draft) !== null &&
    draft.username.length > 0 &&
    draft.username.length <= MAX_USERNAME_LENGTH &&
    draft.password.length <= MAX_PASSWORD_LENGTH
  );
}

export class VaultService {
  private attempts: Promise<void> = Promise.resolve();

  constructor(
    private readonly chromeApi: typeof chrome,
    private readonly lock: LockController,
    private readonly backoff: UnlockBackoff,
    private readonly connect: (distillOrigin: string, token: string | null) => VaultApiPort,
    private readonly kdfIterations: number = KDF_DEFAULT_ITERATIONS,
    private readonly now: () => number = Date.now,
  ) {}

  async pair(address: string, code: string, deviceName: string): Promise<PageCommandAnswer> {
    const distillOrigin = toDistillOrigin(address);
    if (distillOrigin === null) return fail(ANSWER_ERRORS.invalidAddress);
    const trimmedCode = code.trim();
    const trimmedName = deviceName.trim();
    const validInput =
      trimmedCode.length > 0 &&
      trimmedCode.length <= MAX_PAIRING_CODE_INPUT_LENGTH &&
      trimmedName.length > 0 &&
      trimmedName.length <= MAX_DEVICE_NAME_LENGTH;
    if (!validInput) return fail(ANSWER_ERRORS.invalidMessage);
    if (!(await this.chromeApi.permissions.contains({ origins: [hostPattern(distillOrigin)] }))) {
      return fail(ANSWER_ERRORS.missingPermission);
    }
    try {
      const result = await this.connect(distillOrigin, null).pair(trimmedCode, trimmedName);
      await this.lock.lock();
      await savePairing(this.chromeApi, { distillOrigin, deviceId: result.deviceId, token: result.token, invalid: false });
    } catch (error) {
      return fail(error instanceof VaultApiError ? (error.result ?? error.code) : ANSWER_ERRORS.failed);
    }
    await this.reconcileContentScript();
    return OK;
  }

  async forget(): Promise<PageCommandAnswer> {
    await this.lock.lock();
    await clearPairing(this.chromeApi);
    await this.reconcileContentScript();
    return OK;
  }

  async reconcileContentScript(): Promise<void> {
    try {
      const pairing = await loadPairing(this.chromeApi);
      const pattern = pairing === null || pairing.invalid ? null : hostPattern(pairing.distillOrigin);
      const wanted = pattern !== null && (await this.chromeApi.permissions.contains({ origins: [pattern] })) ? pattern : null;
      const [registered] = await this.chromeApi.scripting.getRegisteredContentScripts({ ids: [CONTENT_SCRIPT_ID] });
      if (registered !== undefined) {
        if (wanted !== null && registered.matches?.length === 1 && registered.matches[0] === wanted) return;
        await this.chromeApi.scripting.unregisterContentScripts({ ids: [CONTENT_SCRIPT_ID] });
      }
      if (wanted === null) return;
      await this.chromeApi.scripting.registerContentScripts([
        { id: CONTENT_SCRIPT_ID, matches: [wanted], js: [CONTENT_SCRIPT_FILE], runAt: CONTENT_SCRIPT_RUN_AT },
      ]);
    } catch {
      return;
    }
  }

  async status(askServer: boolean): Promise<VaultStatus> {
    const pairing = await loadPairing(this.chromeApi);
    if (pairing === null) return { state: 'unpaired', distillOrigin: null, initialized: null, backoffMs: 0 };
    const distillOrigin = pairing.distillOrigin;
    const backoffMs = await this.backoff.remainingMs();
    if (pairing.invalid) return { state: 'pairing-invalid', distillOrigin, initialized: null, backoffMs };
    let initialized: boolean | null = null;
    if (askServer) {
      try {
        const view = await this.connect(distillOrigin, pairing.token).getVault();
        initialized = view.initialized;
        const session = await this.lock.current();
        if (session !== null && isStale(session, view)) await this.lock.lock();
      } catch (error) {
        if ((await this.refusal(error)).error === ANSWER_ERRORS.pairingInvalid) {
          return { state: 'pairing-invalid', distillOrigin, initialized: null, backoffMs };
        }
      }
    }
    const state = (await this.lock.current()) === null ? 'locked' : 'unlocked';
    return { state, distillOrigin, initialized, backoffMs };
  }

  async createVault(password: string): Promise<PageCommandAnswer> {
    if (password.length < MIN_VAULT_PASSWORD_LENGTH) return fail(ANSWER_ERRORS.passwordTooShort);
    const api = await this.pairedApi();
    if (typeof api === 'string') return fail(api);
    try {
      const view = await api.getVault();
      if (view.initialized) return fail(ANSWER_ERRORS.needsUnlock);
      const created = await createVault(password, view.vaultId, this.kdfIterations);
      try {
        await api.setKey(view.keyVersion, created.wrapped);
      } catch (error) {
        if (isConflict(error)) return fail(ANSWER_ERRORS.needsUnlock);
        throw error;
      }
      await this.lock.unlock({ vaultId: view.vaultId, keyVersion: view.keyVersion + 1, rawKeyB64: toBase64(created.rawKey) });
      return OK;
    } catch (error) {
      return this.refusal(error);
    }
  }

  unlock(password: string): Promise<PageCommandAnswer> {
    return this.oneAttemptAtATime(() => this.unlockNow(password));
  }

  changePassword(oldPassword: string, newPassword: string): Promise<PageCommandAnswer> {
    return this.oneAttemptAtATime(() => this.changePasswordNow(oldPassword, newPassword));
  }

  private oneAttemptAtATime(attempt: () => Promise<PageCommandAnswer>): Promise<PageCommandAnswer> {
    const answer = this.attempts.then(attempt);
    this.attempts = answer.then(
      () => undefined,
      () => undefined,
    );
    return answer;
  }

  private async unlockNow(password: string): Promise<PageCommandAnswer> {
    const api = await this.pairedApi();
    if (typeof api === 'string') return fail(api);
    const retryAfterMs = await this.backoff.remainingMs();
    if (retryAfterMs > 0) return { ok: false, error: ANSWER_ERRORS.backoff, retryAfterMs };
    try {
      const view = await api.getVault();
      const started = this.now();
      const rawKey = await this.deriveVaultKey(password, view);
      if (!(rawKey instanceof Uint8Array)) return rawKey;
      await this.lock.unlock({ vaultId: view.vaultId, keyVersion: view.keyVersion, rawKeyB64: toBase64(rawKey) });
      return { ok: true, durationMs: this.now() - started };
    } catch (error) {
      return this.refusal(error);
    }
  }

  private async changePasswordNow(oldPassword: string, newPassword: string): Promise<PageCommandAnswer> {
    if (newPassword.length < MIN_VAULT_PASSWORD_LENGTH) return fail(ANSWER_ERRORS.passwordTooShort);
    const api = await this.pairedApi();
    if (typeof api === 'string') return fail(api);
    const retryAfterMs = await this.backoff.remainingMs();
    if (retryAfterMs > 0) return { ok: false, error: ANSWER_ERRORS.backoff, retryAfterMs };
    try {
      const view = await api.getVault();
      const session = await this.lock.current();
      if (session !== null && isStale(session, view)) return await this.lockAsStale();
      const rawKey = await this.deriveVaultKey(oldPassword, view);
      if (!(rawKey instanceof Uint8Array)) return rawKey;
      const wrapped = await rewrapVault(rawKey, newPassword, view.vaultId, this.kdfIterations);
      try {
        await api.setKey(view.keyVersion, wrapped);
      } catch (error) {
        if (isConflict(error)) return await this.lockAsStale();
        throw error;
      }
      await this.lock.unlock({ vaultId: view.vaultId, keyVersion: view.keyVersion + 1, rawKeyB64: toBase64(rawKey) });
      return OK;
    } catch (error) {
      return this.refusal(error);
    }
  }

  async listEntries(): Promise<PageCommandAnswer> {
    try {
      const opened = await this.openVault();
      if (typeof opened === 'string') return fail(opened);
      const entries: EntrySummary[] = [];
      for (const entry of opened.view.entries) {
        if (entry.version === NOT_STORED) continue;
        const secret = await this.decrypt(opened, entry);
        if (!(await this.isStillOpen(opened))) return fail(ANSWER_ERRORS.locked);
        entries.push({
          id: entry.id,
          serviceKey: entry.serviceKey,
          loginUrl: secret?.loginUrl ?? null,
          loginOrigin: secret === null ? null : toServiceOrigin(secret.loginUrl),
          username: secret?.username ?? null,
          siteOrigins: secret?.siteOrigins ?? null,
        });
      }
      return { ok: true, entries };
    } catch (error) {
      return this.refusal(error);
    }
  }

  async saveEntry(draft: EntryDraft): Promise<PageCommandAnswer> {
    const siteOrigins = siteOriginsOf(draft);
    if (!isValidDraft(draft) || siteOrigins === null) return fail(ANSWER_ERRORS.invalidEntry);
    try {
      const opened = await this.openVault();
      if (typeof opened === 'string') return fail(opened);
      const ofService = opened.view.entries.filter((entry) => entry.serviceKey === draft.serviceKey);
      if (ofService.length > 1) return fail(ANSWER_ERRORS.duplicateEntry);
      const existing = ofService[0];
      let password = draft.password;
      if (password === NO_PASSWORD) {
        const previous = existing === undefined ? null : await this.decrypt(opened, existing);
        if (previous === null) return fail(ANSWER_ERRORS.invalidEntry);
        if (!hasSameTarget(previous, draft.loginUrl, siteOrigins)) return fail(ANSWER_ERRORS.passwordRequired);
        password = previous.password;
      }
      const secret: EntrySecret = { loginUrl: draft.loginUrl, username: draft.username, password, siteOrigins };
      if (!fitsOneEntry(secret)) return fail(ANSWER_ERRORS.invalidEntry);
      const entryId = existing?.id ?? (await opened.api.reserveEntry(draft.serviceKey));
      if (!(await this.isStillOpen(opened))) return fail(ANSWER_ERRORS.locked);
      const version = (existing?.version ?? 0) + 1;
      const context = { vaultId: opened.view.vaultId, entryId, version, serviceKey: draft.serviceKey };
      await opened.api.storeEntry(entryId, version, await encryptEntry(opened.rawKey, context, secret));
      return OK;
    } catch (error) {
      return this.refusal(error);
    }
  }

  async deleteEntry(entryId: string): Promise<PageCommandAnswer> {
    if (!isGuid(entryId)) return fail(ANSWER_ERRORS.invalidMessage);
    const api = await this.pairedApi();
    if (typeof api === 'string') return fail(api);
    if ((await this.lock.current()) === null) return fail(ANSWER_ERRORS.locked);
    try {
      await api.deleteEntry(entryId);
      return OK;
    } catch (error) {
      return this.refusal(error);
    }
  }

  lookupSecret(entryId: string): Promise<SecretLookup> {
    return isGuid(entryId) ? this.lookup((entry) => entry.id === entryId) : Promise.resolve(SECRET_REFUSED);
  }

  lookupByService(serviceKey: string): Promise<SecretLookup> {
    return this.lookup((entry) => entry.serviceKey === serviceKey);
  }

  async hasEntryFor(serviceKey: string): Promise<boolean> {
    const api = await this.pairedApi();
    if (typeof api === 'string') return false;
    try {
      return (await api.getVault()).entries.some((entry) => entry.serviceKey === serviceKey && entry.encrypted !== null);
    } catch (error) {
      await this.refusal(error);
      return false;
    }
  }

  async entryPassword(entryId: string): Promise<PageCommandAnswer> {
    const lookup = await this.lookupSecret(entryId);
    if (lookup.status === 'found') return { ok: true, password: lookup.secret.password };
    return fail(lookup.status === 'locked' ? ANSWER_ERRORS.locked : ANSWER_ERRORS.failed);
  }

  async loadSecret(entryId: string): Promise<EntrySecret | null> {
    const lookup = await this.lookupSecret(entryId);
    return lookup.status === 'found' ? lookup.secret : null;
  }

  async findEntryByOrigin(origin: string): Promise<string | null> {
    try {
      const opened = await this.openVault();
      if (typeof opened === 'string') {
        logFillReason(VAULT_NOT_OPEN, origin, opened);
        return null;
      }
      const readableOrigins: string[] = [];
      for (const entry of opened.view.entries) {
        const secret = await this.decrypt(opened, entry);
        const entryOrigin = secret === null ? null : toServiceOrigin(secret.loginUrl);
        if (entryOrigin === origin) return entry.id;
        if (entryOrigin !== null) readableOrigins.push(entryOrigin);
      }
      logFillReason(NO_ENTRY_FOR_ORIGIN, origin, describeEntries(opened.view.entries.length, readableOrigins));
      return null;
    } catch (error) {
      const refusal = await this.refusal(error);
      logFillReason(VAULT_NOT_OPEN, origin, refusal.error);
      return null;
    }
  }

  private async lookup(matches: (entry: DeviceVaultEntry) => boolean): Promise<SecretLookup> {
    try {
      const opened = await this.openVault();
      if (typeof opened === 'string') return SECRET_LOCKED;
      const entry = opened.view.entries.find(matches);
      const secret = entry === undefined ? null : await this.decrypt(opened, entry);
      return entry === undefined || secret === null ? SECRET_REFUSED : { status: 'found', entryId: entry.id, secret };
    } catch (error) {
      await this.refusal(error);
      return SECRET_REFUSED;
    }
  }

  private async pairedApi(): Promise<VaultApiPort | string> {
    const pairing = await loadPairing(this.chromeApi);
    if (pairing === null) return ANSWER_ERRORS.notPaired;
    if (pairing.invalid) return ANSWER_ERRORS.pairingInvalid;
    return this.connect(pairing.distillOrigin, pairing.token);
  }

  private async openVault(): Promise<OpenVault | string> {
    const api = await this.pairedApi();
    if (typeof api === 'string') return api;
    const session = await this.lock.current();
    if (session === null) return ANSWER_ERRORS.locked;
    const view = await api.getVault();
    if ((await this.lock.current())?.rawKeyB64 !== session.rawKeyB64) return ANSWER_ERRORS.locked;
    if (isStale(session, view)) {
      await this.lock.lock();
      return ANSWER_ERRORS.needsUnlock;
    }
    return { api, view, rawKey: fromBase64(session.rawKeyB64) };
  }

  private async isStillOpen(opened: OpenVault): Promise<boolean> {
    return (await this.lock.current())?.rawKeyB64 === toBase64(opened.rawKey);
  }

  private async lockAsStale(): Promise<PageCommandAnswer> {
    await this.lock.lock();
    return fail(ANSWER_ERRORS.needsUnlock);
  }

  private async deriveVaultKey(password: string, view: DeviceVaultView): Promise<Uint8Array | PageCommandAnswer> {
    if (!view.initialized || view.wrapped === null) return fail(ANSWER_ERRORS.vaultNotInitialized);
    try {
      const rawKey = await unlockVault(password, view.vaultId, view.wrapped);
      await this.backoff.recordSuccess();
      return rawKey;
    } catch (error) {
      if (!(error instanceof VaultCryptoError) || error.code !== 'unlock-failed') throw error;
      await this.backoff.recordFailure();
      return { ok: false, error: ANSWER_ERRORS.wrongPassword, retryAfterMs: await this.backoff.remainingMs() };
    }
  }

  private async decrypt(opened: OpenVault, entry: DeviceVaultEntry): Promise<EntrySecret | null> {
    if (entry.encrypted === null) return null;
    const context = { vaultId: opened.view.vaultId, entryId: entry.id, version: entry.version, serviceKey: entry.serviceKey };
    try {
      return await decryptEntry(opened.rawKey, context, entry.encrypted);
    } catch {
      return null;
    }
  }

  private async refusal(error: unknown): Promise<PageCommandAnswer> {
    if (error instanceof VaultApiError) {
      if (error.code !== 'unauthorized') return fail(error.result ?? error.code);
      await markPairingInvalid(this.chromeApi);
      return fail(ANSWER_ERRORS.pairingInvalid);
    }
    if (error instanceof VaultCryptoError && error.code === 'kdf-rejected') return fail(ANSWER_ERRORS.kdfRejected);
    return fail(ANSWER_ERRORS.failed);
  }
}
