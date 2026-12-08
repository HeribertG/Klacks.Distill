// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * «Hilfsprogramm einspielen» for the Signal helper, shared by the add dialog and the channel setup guide: one install at a time; while
 * it runs, installing is true; afterwards resultKey names the outcome in plain words (installed, already there, not published yet,
 * download failed, check failed, not for this system, own helper configured, already running, could not be saved) or the error of the
 * request (409 already running, 401 none: the sign-in page takes over). After a success installs counts up; whoever shows helper state
 * (the card's data flow, the guide's bubble) watches it and reads again, so Signal becomes selectable and no callback of a component
 * that may be gone meanwhile runs. Provided in root, so an install that runs goes on when the dialog closes;
 * reset forgets the last result (the dialog calls it when it opens, the guide when it closes), so an old message never comes back.
 * @param installing - True while the install request is open
 * @param resultKey - i18n key of the last result; null before the first and while one runs
 * @param succeeded - True when the last result was a success
 * @param installs - Number of successful installs since the app started
 */
import { inject, Injectable, signal } from '@angular/core';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { SignalHelperInstallOutcome } from '../../domain/models/linked-devices/signal-helper-install-outcome.type';
import { DataLinkedDevicesService } from '../../infrastructure/api/data-linked-devices.service';
import { statusOf } from '../shared/http-status.helper';
import {
  SIGNAL_HELPER_INSTALL_ERROR_KEYS,
  SIGNAL_HELPER_OUTCOME_KEYS,
  SIGNAL_HELPER_SUCCESS_OUTCOMES,
  SIGNAL_HELPER_UNKNOWN_OUTCOME_KEY,
} from './signal-helper-install-text-keys.constants';

@Injectable({ providedIn: 'root' })
export class SignalHelperInstallService {
  private readonly api = inject(DataLinkedDevicesService);
  private readonly running = signal(false);
  private readonly result = signal<string | null>(null);
  private readonly success = signal(false);
  private readonly completed = signal(0);

  readonly installing = this.running.asReadonly();
  readonly resultKey = this.result.asReadonly();
  readonly succeeded = this.success.asReadonly();
  readonly installs = this.completed.asReadonly();

  install(): void {
    if (this.running()) return;
    this.running.set(true);
    this.result.set(null);
    this.success.set(false);
    this.api.installSignalHelper().subscribe({
      next: (answer) => this.finish(answer.outcome),
      error: (error: unknown) => {
        this.running.set(false);
        const status = statusOf(error);
        if (status !== HttpStatus.UNAUTHORIZED) this.result.set(errorKeyFor(status, SIGNAL_HELPER_INSTALL_ERROR_KEYS));
      },
    });
  }

  reset(): void {
    if (this.running()) return;
    this.result.set(null);
    this.success.set(false);
  }

  private finish(outcome: SignalHelperInstallOutcome): void {
    this.running.set(false);
    const succeeded = SIGNAL_HELPER_SUCCESS_OUTCOMES.includes(outcome);
    this.success.set(succeeded);
    this.result.set(Object.hasOwn(SIGNAL_HELPER_OUTCOME_KEYS, outcome) ? SIGNAL_HELPER_OUTCOME_KEYS[outcome] : SIGNAL_HELPER_UNKNOWN_OUTCOME_KEY);
    if (succeeded) this.completed.update((count) => count + 1);
  }
}
