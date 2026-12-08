// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the WhatsApp and Signal parts of the card "Konten": the helper list (whether the helper program of each network is
 * installed and verified; the API checks the binary on every call and may need about 10 s per network, so the list loads in the
 * background and the add choice waits for it), the supervisor's session list of the linked-device accounts (memory only on the
 * server, empty after a restart until its first tick) and «Erneut versuchen» for a helper whose restarts were stopped. A helper
 * counts as usable only when the list was answered and names it available; while the list loads, failed or misses a network, that
 * network is not usable, and unavailableKey says why in plain words (still checking, the check failed, or the reason the API named;
 * for a Signal helper Distill can install itself it points to «Hilfsprogramm einspielen» instead of the next update).
 * signalInstallOffered tells whether that command is offered (installable or a newer version published), shownKeyFor turns a
 * state or test text of a Signal account into the one that points to it while it is offered; after every successful install (from
 * any place) the helper and session lists are read again (the server restarts running Signal helpers on the new program). A restart runs once per account at a time; 204 reads the session list again, 404 and 409 leave a text for
 * that account, a 401 none (the sign-in page takes over). Provided by the card, so everything ends with the page; the dialogs share it
 * through the card's injector.
 * @param helpers - The helper list as the API answered it last
 * @param helpersLoading - True while the helper list is read
 * @param helpersErrorKey - i18n key of the error of the last helper list read; null when it worked
 * @param helpersAnswered - True once the helper list was answered at least once
 * @param sessions - The session list as the API answered it last
 * @param restarting - Ids of the accounts whose restart request is open
 * @param restartErrors - Per account id the i18n key of its refused restart
 */
import { DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { LinkedDeviceHelperInfo } from '../../domain/models/linked-devices/linked-device-helper-info.interface';
import { LinkedDeviceNetwork } from '../../domain/models/linked-devices/linked-device-network.type';
import { LinkedDeviceSession } from '../../domain/models/linked-devices/linked-device-session.interface';
import { DataLinkedDevicesService } from '../../infrastructure/api/data-linked-devices.service';
import { statusOf } from '../shared/http-status.helper';
import { LoadedResource } from '../shared/loaded-resource';
import { SIGNAL_NETWORK } from '../../domain/constants/linked-devices.constants';
import { SIGNAL_KIND } from '../../domain/constants/source-kinds.constants';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { SIGNAL_HELPER_MANAGED_REASON_KEYS, SIGNAL_HELPER_MANAGED_STATE_KEYS } from './signal-helper-install-text-keys.constants';
import { SignalHelperInstallService } from './signal-helper-install.service';
import {
  HELPER_CHECK_FAILED_KEY,
  HELPER_CHECKING_KEY,
  HELPER_REASON_KEYS,
  HELPER_UNKNOWN_REASON_KEY,
  RESTART_ERROR_KEYS,
} from './linked-device-text-keys.constants';

const withoutId = <TValue>(record: Readonly<Record<string, TValue>>, id: string): Readonly<Record<string, TValue>> =>
  Object.fromEntries(Object.entries(record).filter(([key]) => key !== id));

@Injectable()
export class LinkedDevicesPageService {
  private readonly api = inject(DataLinkedDevicesService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly helperList = new LoadedResource<readonly LinkedDeviceHelperInfo[]>(() => this.api.helpers(), [], this.destroyRef);
  private readonly sessionList = new LoadedResource<readonly LinkedDeviceSession[]>(() => this.api.sessions(), [], this.destroyRef);
  private readonly restartingState = signal<ReadonlySet<string>>(new Set());
  private readonly restartErrorsState = signal<Readonly<Record<string, string>>>({});
  private readonly signalInstall = inject(SignalHelperInstallService);

  readonly helpers = this.helperList.value;
  readonly helpersLoading = this.helperList.loading;
  readonly helpersErrorKey = this.helperList.errorKey;
  readonly helpersAnswered = this.helperList.answered;
  readonly sessions = this.sessionList.value;
  readonly restarting = this.restartingState.asReadonly();
  readonly restartErrors = this.restartErrorsState.asReadonly();

  constructor() {
    const seen = this.signalInstall.installs();
    effect(() => {
      if (this.signalInstall.installs() !== seen) untracked(() => this.afterSignalInstall());
    });
  }

  loadHelpers(): void {
    if (!this.helperList.loading()) this.helperList.load();
  }

  loadSessions(): void {
    this.sessionList.load();
  }

  helperOf(network: LinkedDeviceNetwork): LinkedDeviceHelperInfo | null {
    return this.helpers().find((helper) => helper.network === network) ?? null;
  }

  isUsable(network: LinkedDeviceNetwork): boolean {
    return this.helperOf(network)?.available === true;
  }

  unavailableKey(network: LinkedDeviceNetwork): string | null {
    const helper = this.helperOf(network);
    if (helper?.available === true) return null;
    if (this.helperList.loading()) return HELPER_CHECKING_KEY;
    if (helper === null) return this.helperList.errorKey() !== null ? HELPER_CHECK_FAILED_KEY : HELPER_UNKNOWN_REASON_KEY;
    const reason = helper.reason;
    if (reason === null || !Object.hasOwn(HELPER_REASON_KEYS, reason)) return HELPER_UNKNOWN_REASON_KEY;
    const managed = helper.installable ? SIGNAL_HELPER_MANAGED_REASON_KEYS[reason] : undefined;
    return managed ?? HELPER_REASON_KEYS[reason];
  }

  signalInstallOffered(): boolean {
    const helper = this.helperOf(SIGNAL_NETWORK);
    return !this.helperList.loading() && (helper?.installable === true || helper?.updateAvailable === true);
  }

  signalUpdateAvailable(): boolean {
    return this.helperOf(SIGNAL_NETWORK)?.updateAvailable === true;
  }

  isSignal(kind: SourceKind): boolean {
    return kind === SIGNAL_KIND;
  }

  offersSignalInstallFor(kind: SourceKind): boolean {
    return this.isSignal(kind) && this.signalInstallOffered();
  }

  shownKeyFor(kind: SourceKind, key: string): string {
    return this.offersSignalInstallFor(kind) && Object.hasOwn(SIGNAL_HELPER_MANAGED_STATE_KEYS, key) ? SIGNAL_HELPER_MANAGED_STATE_KEYS[key] : key;
  }

  private afterSignalInstall(): void {
    this.loadHelpers();
    this.loadSessions();
  }

  sessionOf(accountId: string): LinkedDeviceSession | null {
    return this.sessions().find((session) => session.accountId === accountId) ?? null;
  }

  restart(accountId: string): void {
    if (this.restartingState().has(accountId)) return;
    this.restartingState.update((ids) => new Set([...ids, accountId]));
    this.restartErrorsState.update((errors) => withoutId(errors, accountId));
    this.api
      .restart(accountId)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => this.afterRestart(accountId, null),
        error: (error: unknown) => this.afterRestart(accountId, error),
      });
  }

  private afterRestart(accountId: string, error: unknown): void {
    this.restartingState.update((ids) => new Set([...ids].filter((id) => id !== accountId)));
    if (error !== null) {
      const status = statusOf(error);
      if (status === HttpStatus.UNAUTHORIZED) return;
      this.restartErrorsState.update((errors) => ({ ...errors, [accountId]: errorKeyFor(status, RESTART_ERROR_KEYS) }));
    }
    this.sessionList.load();
  }
}
