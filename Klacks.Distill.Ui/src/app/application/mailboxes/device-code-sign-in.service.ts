// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Runs one Microsoft device-code sign-in: starts it (new mailbox, renewal, or the setup of the open links in Outlook, which
 * has its own start and complete texts), then asks the API whether the user finished,
 * strictly one question at a time (the next wait starts only after the previous answer) and never more often than the
 * interval Microsoft gave (at least one second and at most one minute; five seconds when the API gives no usable number).
 * Final answers end it with a text key; transient failures are counted, and after three in a row it stops instead of
 * pretending to wait, saying that Distill is not reachable (last failure status 0) or that Distill reported an error (any
 * other transient status). A start answer whose expiry time is missing, unreadable, not in the future or more than 30
 * minutes ahead is refused as 'could not be started correctly' (no code is shown, nothing is asked): a wrong answer is
 * never worked around. It stops at the expiry time (read as UTC, with one interval of grace for a clock that runs ahead;
 * the API's 410 is the authority), after 30 minutes of waiting in total whatever the server or the clock says (the waits
 * are added up, so a clock that stands still or jumps cannot keep it running), on 401 without a text of its own (the
 * sign-in page takes over), on stop() and when its injector is destroyed. Every request carries a generation number, so
 * an answer of an earlier sign-in is dropped even if it arrives.
 * @param phase - Where the sign-in stands
 * @param started - Code, link and timing from the API; null before the start answered
 * @param completion - Result once the sign-in succeeded
 * @param messageKey - i18n key of the final or problem text; null while waiting and after a 401
 * @param failures - Transient failures in a row
 * @param requestOpen - True while a start or complete request has not been answered
 */
import { HttpResponse } from '@angular/common/http';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Observable, Subscription, switchMap, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import {
  DEVICE_CODE_DEFAULT_INTERVAL_SECONDS,
  DEVICE_CODE_MAX_CONSECUTIVE_FAILURES,
  DEVICE_CODE_MAX_INTERVAL_SECONDS,
  DEVICE_CODE_MAX_TOTAL_WAIT_MINUTES,
  DEVICE_CODE_MAX_VALIDITY_MINUTES,
  DEVICE_CODE_MIN_INTERVAL_SECONDS,
} from '../../domain/constants/polling.constants';
import { MILLISECONDS_PER_SECOND, SECONDS_PER_MINUTE } from '../../domain/constants/time.constants';
import { parseTimestamp } from '../../domain/helpers/date-format.helper';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { isTransientStatus, statusOf } from '../shared/http-status.helper';
import { MicrosoftSignInCompletion } from '../../domain/models/microsoft/microsoft-sign-in-completion.interface';
import { MicrosoftSignInStart } from '../../domain/models/microsoft/microsoft-sign-in-start.interface';
import { StartMicrosoftSignInRequest } from '../../domain/models/microsoft/start-microsoft-sign-in-request.interface';
import { DataMicrosoftSignInService } from '../../infrastructure/api/data-microsoft-sign-in.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { DeviceCodePhase } from './device-code-phase.type';
import {
  DEVICE_CODE_CONNECTION_LOST_KEY,
  DEVICE_CODE_DONE_KEY,
  DEVICE_CODE_DONE_UNVERIFIED_KEY,
  DEVICE_CODE_EXPIRED_KEY,
  DEVICE_CODE_OPEN_LINKS_DONE_KEY,
  DEVICE_CODE_SERVER_ERROR_KEY,
  DEVICE_CODE_START_INVALID_KEY,
  MICROSOFT_COMPLETE_ERROR_KEYS,
  MICROSOFT_OPEN_LINKS_COMPLETE_ERROR_KEYS,
  MICROSOFT_OPEN_LINKS_START_ERROR_KEYS,
  MICROSOFT_RENEW_ERROR_KEYS,
  MICROSOFT_START_ERROR_KEYS,
} from './microsoft-sign-in-text-keys.constants';

type ErrorKeys = Readonly<Partial<Record<number, string>>>;

const MAX_VALIDITY_MS = DEVICE_CODE_MAX_VALIDITY_MINUTES * SECONDS_PER_MINUTE * MILLISECONDS_PER_SECOND;
const MAX_TOTAL_WAIT_MS = DEVICE_CODE_MAX_TOTAL_WAIT_MINUTES * SECONDS_PER_MINUTE * MILLISECONDS_PER_SECOND;

@Injectable()
export class DeviceCodeSignInService {
  private readonly api = inject(DataMicrosoftSignInService);
  private readonly wait = inject(WAIT);
  private readonly now = inject(CLOCK);
  private generation = 0;
  private running = new Subscription();
  private waitedMs = 0;
  private completeErrorKeys: ErrorKeys = MICROSOFT_COMPLETE_ERROR_KEYS;

  readonly phase = signal<DeviceCodePhase>('starting');
  readonly started = signal<MicrosoftSignInStart | null>(null);
  readonly completion = signal<MicrosoftSignInCompletion | null>(null);
  readonly messageKey = signal<string | null>(null);
  readonly failures = signal(0);
  readonly requestOpen = signal(false);

  constructor() {
    inject(DestroyRef).onDestroy(() => this.stop());
  }

  startNew(request: StartMicrosoftSignInRequest): void {
    this.begin(this.api.start(request), MICROSOFT_START_ERROR_KEYS, MICROSOFT_COMPLETE_ERROR_KEYS);
  }

  startRenew(accountId: string): void {
    this.begin(this.api.renew(accountId), MICROSOFT_RENEW_ERROR_KEYS, MICROSOFT_COMPLETE_ERROR_KEYS);
  }

  startOpenLinks(accountId: string): void {
    this.begin(this.api.startOpenLinks(accountId), MICROSOFT_OPEN_LINKS_START_ERROR_KEYS, MICROSOFT_OPEN_LINKS_COMPLETE_ERROR_KEYS);
  }

  retryAfterConnectionProblem(): void {
    const started = this.started();
    if (this.phase() !== 'connection-problem' || started === null) return;
    if (this.isExpired(started)) {
      this.finish('failed', DEVICE_CODE_EXPIRED_KEY);
      return;
    }
    this.failures.set(0);
    this.messageKey.set(null);
    this.phase.set('waiting');
    this.schedule(this.generation, started);
  }

  stop(): void {
    this.generation += 1;
    this.running.unsubscribe();
    this.running = new Subscription();
    this.requestOpen.set(false);
  }

  private begin(request: Observable<MicrosoftSignInStart>, errorKeys: ErrorKeys, completeErrorKeys: ErrorKeys): void {
    this.stop();
    this.completeErrorKeys = completeErrorKeys;
    const generation = this.generation;
    this.phase.set('starting');
    this.started.set(null);
    this.completion.set(null);
    this.messageKey.set(null);
    this.failures.set(0);
    this.waitedMs = 0;
    this.requestOpen.set(true);
    this.running.add(
      request.subscribe({
        next: (started) => {
          if (generation !== this.generation) return;
          if (!this.hasUsableExpiry(started)) {
            this.finish('failed', DEVICE_CODE_START_INVALID_KEY);
            return;
          }
          this.requestOpen.set(false);
          this.started.set(started);
          this.phase.set('waiting');
          this.schedule(generation, started);
        },
        error: (error: unknown) => {
          if (generation !== this.generation) return;
          const status = statusOf(error);
          this.finish('failed', status === HttpStatus.UNAUTHORIZED ? null : errorKeyFor(status, errorKeys));
        },
      }),
    );
  }

  private schedule(generation: number, started: MicrosoftSignInStart): void {
    const intervalMs = this.intervalMs(started);
    if (this.waitedMs + intervalMs > MAX_TOTAL_WAIT_MS) {
      this.finish('failed', DEVICE_CODE_EXPIRED_KEY);
      return;
    }
    this.waitedMs += intervalMs;
    this.running.add(
      this.wait(intervalMs)
        .pipe(
          tap(() => this.requestOpen.set(true)),
          switchMap(() => this.api.complete(started.signInId)),
        )
        .subscribe({
          next: (response) => this.onAnswer(generation, started, response),
          error: (error: unknown) => this.onFailure(generation, started, error),
        }),
    );
  }

  private onAnswer(generation: number, started: MicrosoftSignInStart, response: HttpResponse<MicrosoftSignInCompletion | null>): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    this.failures.set(0);
    const completion = response.body;
    if (response.status === HttpStatus.ACCEPTED || completion === null) {
      this.waitAgain(generation, started);
      return;
    }
    this.completion.set(completion);
    this.finish('done', completionKey(completion));
  }

  private onFailure(generation: number, started: MicrosoftSignInStart, error: unknown): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) {
      this.finish('failed', null);
      return;
    }
    if (!isTransientStatus(status)) {
      this.finish('failed', errorKeyFor(status, this.completeErrorKeys));
      return;
    }
    const failures = this.failures() + 1;
    this.failures.set(failures);
    if (failures >= DEVICE_CODE_MAX_CONSECUTIVE_FAILURES) {
      this.phase.set('connection-problem');
      this.messageKey.set(status === HttpStatus.UNREACHABLE ? DEVICE_CODE_CONNECTION_LOST_KEY : DEVICE_CODE_SERVER_ERROR_KEY);
      return;
    }
    this.waitAgain(generation, started);
  }

  private waitAgain(generation: number, started: MicrosoftSignInStart): void {
    if (this.isExpired(started)) {
      this.finish('failed', DEVICE_CODE_EXPIRED_KEY);
      return;
    }
    this.phase.set('waiting');
    this.schedule(generation, started);
  }

  private finish(phase: DeviceCodePhase, key: string | null): void {
    this.stop();
    this.phase.set(phase);
    this.messageKey.set(key);
  }

  private intervalMs(started: MicrosoftSignInStart): number {
    const seconds = Number.isFinite(started.intervalSeconds) ? started.intervalSeconds : DEVICE_CODE_DEFAULT_INTERVAL_SECONDS;
    const clamped = Math.min(Math.max(seconds, DEVICE_CODE_MIN_INTERVAL_SECONDS), DEVICE_CODE_MAX_INTERVAL_SECONDS);
    return clamped * MILLISECONDS_PER_SECOND;
  }

  private hasUsableExpiry(started: MicrosoftSignInStart): boolean {
    const expires = parseTimestamp(started.expiresUtc);
    if (expires === null) return false;
    const remaining = expires.getTime() - this.now();
    return remaining > 0 && remaining <= MAX_VALIDITY_MS;
  }

  private isExpired(started: MicrosoftSignInStart): boolean {
    const expires = parseTimestamp(started.expiresUtc);
    return expires === null || this.now() >= expires.getTime() + this.intervalMs(started);
  }
}

function completionKey(completion: MicrosoftSignInCompletion): string {
  if (completion.openLinksEnabled === true) return DEVICE_CODE_OPEN_LINKS_DONE_KEY;
  return completion.mailboxVerified ? DEVICE_CODE_DONE_KEY : DEVICE_CODE_DONE_UNVERIFIED_KEY;
}
