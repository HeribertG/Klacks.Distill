// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import type { DeviceVaultEntry } from '../../src/api/device-vault-entry.interface.js';
import type { DeviceVaultView } from '../../src/api/device-vault-view.interface.js';
import type { PairingResult } from '../../src/api/pairing-result.interface.js';
import { VaultApiError } from '../../src/api/vault-api-error.js';
import type { VaultApiPort } from '../../src/api/vault-api-port.interface.js';
import type { EncryptedEntry } from '../../src/crypto/encrypted-entry.interface.js';
import type { WrappedVaultKey } from '../../src/crypto/wrapped-vault-key.interface.js';

export class FakeVaultServer implements VaultApiPort {
  vaultId: string = crypto.randomUUID();
  keyVersion = 0;
  wrapped: WrappedVaultKey | null = null;
  entries: DeviceVaultEntry[] = [];
  readonly calls: string[] = [];
  readonly tokens: (string | null)[] = [];
  readonly origins: string[] = [];
  failNext: VaultApiError | null = null;
  failOn: string | null = null;
  holdVault: Promise<void> | null = null;
  afterCall: ((call: string) => Promise<void>) | null = null;
  pairingResult: PairingResult = { deviceId: '7c9e6679-7425-40de-944b-e07fc1f90ae7', token: 'distill_vault_0123456789abcdef' };

  readonly connect = (distillOrigin: string, token: string | null): VaultApiPort => {
    this.origins.push(distillOrigin);
    this.tokens.push(token);
    return this;
  };

  async pair(code: string, deviceName: string): Promise<PairingResult> {
    this.enter(`pair:${code}:${deviceName}`);
    return this.pairingResult;
  }

  async getVault(): Promise<DeviceVaultView> {
    this.enter('getVault');
    if (this.holdVault !== null) await this.holdVault;
    await this.afterCall?.('getVault');
    return structuredClone({
      vaultId: this.vaultId,
      initialized: this.wrapped !== null,
      keyVersion: this.keyVersion,
      wrapped: this.wrapped,
      entries: this.entries,
    });
  }

  async setKey(expectedKeyVersion: number, wrapped: WrappedVaultKey): Promise<void> {
    this.enter(`setKey:${expectedKeyVersion}`);
    if (expectedKeyVersion !== this.keyVersion) throw new VaultApiError('conflict', 'VersionConflict');
    this.wrapped = structuredClone(wrapped);
    this.keyVersion += 1;
  }

  async reserveEntry(serviceKey: string): Promise<string> {
    this.enter(`reserveEntry:${serviceKey}`);
    if (this.wrapped === null) throw new VaultApiError('conflict', 'VaultNotInitialized');
    if (this.entries.some((entry) => entry.serviceKey === serviceKey)) throw new VaultApiError('conflict', 'ServiceKeyTaken');
    const id = crypto.randomUUID();
    this.entries.push({ id, serviceKey, version: 0, encrypted: null });
    await this.afterCall?.('reserveEntry');
    return id;
  }

  async storeEntry(id: string, version: number, encrypted: EncryptedEntry): Promise<void> {
    this.enter(`storeEntry:${id}:${version}`);
    const entry = this.entries.find((candidate) => candidate.id === id);
    if (entry === undefined) throw new VaultApiError('not-found');
    if (version !== entry.version + 1) throw new VaultApiError('conflict', 'VersionConflict');
    entry.version = version;
    entry.encrypted = structuredClone(encrypted);
  }

  async deleteEntry(id: string): Promise<void> {
    this.enter(`deleteEntry:${id}`);
    const index = this.entries.findIndex((candidate) => candidate.id === id);
    if (index < 0) throw new VaultApiError('not-found');
    this.entries.splice(index, 1);
  }

  count(prefix: string): number {
    return this.calls.filter((call) => call.startsWith(prefix)).length;
  }

  private enter(call: string): void {
    this.calls.push(call);
    const failure = this.failNext;
    if (failure !== null && (this.failOn === null || call.startsWith(this.failOn))) {
      this.failNext = null;
      this.failOn = null;
      throw failure;
    }
  }
}
