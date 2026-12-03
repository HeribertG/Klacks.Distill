// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Runs one Misskey authorisation (MiAuth) for a new server or the renewal of a stored token: starts it, then ticks once a second and,
 * whenever the interval the API gave (1 to 60 seconds, five when it gives no usable number) is over, asks Distill's own backend
 * whether the owner confirmed it on his server, strictly one question at a time; the browser never asks the server. One clock drives
 * the countdown and the questions. pending keeps asking (Misskey answers the same for "not yet" and "refused", so a refusal only shows
 * when the time runs out); rateLimited waits as long as the server asked (at most 600 seconds, never beyond the end of the attempt);
 * created and renewed end it as done and read the account list again; expired, alreadyExists, wrongAccount, missingPermission and
 * failed end it as failed with their own text key; a 404 is expired; a 401 ends it without a text (the sign-in page takes over).
 * Every other end that leaves the attempt possibly open at the API (a refusal that is no passing disturbance, a state word it does
 * not know, also "denied", which Misskey never sends, or a created or renewed answer without an account) also sends the DELETE,
 * errors swallowed, so the attempt does not keep one of the three places the server allows. After three passing failures in a row it
 * stops asking and says that Distill is not reachable (status 0) or reported an error, until retryAfterConnectionProblem(). A start
 * answer that cannot be used (no id, no time or one over 30 minutes, or a consent link that is not exactly the link the API builds
 * on the server's own host) is refused with refusalKey, its id, if there is one, is cancelled, and no link is ever shown for it.
 * authorizeLink holds the checked consent link only while the attempt waits; it is never logged. Every request carries a
 * generation number, so the answer of an earlier attempt is dropped. cancel() sends the DELETE for an attempt that is still pending,
 * outside every lifetime (the data service is provided in root), also when this service is destroyed. When the tab becomes visible
 * again while the service waits, no question is open and the server has not asked to slow down, it asks at once: the owner comes
 * back from the consent tab, and background tabs run their timers late.
 * @param phase - Where the authorisation stands
 * @param authorizeLink - The checked consent link while the attempt waits; null otherwise
 * @param completion - The answer that created or renewed the account; null before
 * @param messageKey - i18n key of the final or problem text; null while waiting and after a 401
 * @param refusalKey - i18n key of why the last start was refused; null when it was not
 * @param refusalSeconds - The wait a 429 named; null otherwise
 * @param failures - Passing failures in a row
 * @param requestOpen - True while a start or a poll request has not been answered
 * @param remainingSeconds - Seconds until the attempt runs out, never below zero
 * @param slowedDown - True while the server has asked to ask less often
 */
import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MisskeyConstants } from '../../domain/constants/misskey.constants';
import {
  DEVICE_CODE_DEFAULT_INTERVAL_SECONDS,
  DEVICE_CODE_MAX_CONSECUTIVE_FAILURES,
  DEVICE_CODE_MAX_INTERVAL_SECONDS,
  DEVICE_CODE_MAX_VALIDITY_MINUTES,
  DEVICE_CODE_MIN_INTERVAL_SECONDS,
} from '../../domain/constants/polling.constants';
import { MIN_RETRY_AFTER_SECONDS } from '../../domain/constants/retry-after.constants';
import { MILLISECONDS_PER_SECOND, SECONDS_PER_MINUTE } from '../../domain/constants/time.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { safeMisskeyAuthorizeUrl } from '../../domain/helpers/misskey-authorize-url.helper';
import { MisskeyAuthorisationStarted } from '../../domain/models/misskey/misskey-authorisation-started.interface';
import { MisskeyAuthorisationStatus } from '../../domain/models/misskey/misskey-authorisation-status.interface';
import { StartMisskeyAuthorisationRequest } from '../../domain/models/misskey/start-misskey-authorisation-request.interface';
import { DataMisskeyAccountsService } from '../../infrastructure/api/data-misskey-accounts.service';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { isTransientStatus, statusOf } from '../shared/http-status.helper';
import { MisskeyAuthorisationPhase } from './misskey-authorisation-phase.type';
import { misskeyRefusal } from './misskey-refusal.helper';
import { MisskeyStartCall } from './misskey-start-call.interface';
import {
  MISSKEY_CONNECTION_LOST_KEY,
  MISSKEY_EXPIRED_KEY,
  MISSKEY_FAILED_KEY,
  MISSKEY_RENEW_ERROR_KEYS,
  MISSKEY_SERVER_ERROR_KEY,
  MISSKEY_START_ERROR_KEYS,
  MISSKEY_START_INVALID_KEY,
  MISSKEY_STATE_KEYS,
} from './misskey-text-keys.constants';

type ErrorKeys = Readonly<Partial<Record<number, string>>>;

const MAX_VALIDITY_SECONDS = DEVICE_CODE_MAX_VALIDITY_MINUTES * SECONDS_PER_MINUTE;
const NO_ATTEMPT = '';

@Injectable()
export class MisskeyAuthorisationService {
  private readonly api = inject(DataMisskeyAccountsService);
  private readonly page = inject(MailboxesPageService);
  private readonly wait = inject(WAIT);
  private readonly now = inject(CLOCK);
  private readonly document = inject(DOCUMENT);
  private generation = 0;
  private running = new Subscription();
  private attemptId = NO_ATTEMPT;
  private deadlineMs = 0;
  private intervalMs = 0;
  private nextPollAtMs = 0;
  private lastStart: MisskeyStartCall | null = null;

  readonly phase = signal<MisskeyAuthorisationPhase>('idle');
  readonly authorizeLink = signal<string | null>(null);
  readonly completion = signal<MisskeyAuthorisationStatus | null>(null);
  readonly messageKey = signal<string | null>(null);
  readonly refusalKey = signal<string | null>(null);
  readonly refusalSeconds = signal<number | null>(null);
  readonly failures = signal(0);
  readonly requestOpen = signal(false);
  readonly remainingSeconds = signal(0);
  readonly slowedDown = signal(false);

  constructor() {
    const onVisibilityChange = (): void => this.pollWhenVisible();
    this.document.addEventListener('visibilitychange', onVisibilityChange);
    inject(DestroyRef).onDestroy(() => {
      this.document.removeEventListener('visibilitychange', onVisibilityChange);
      this.cancel();
    });
  }

  startNew(request: StartMisskeyAuthorisationRequest): void {
    this.begin({ send: () => this.api.start(request), server: request.server, errorKeys: MISSKEY_START_ERROR_KEYS });
  }

  startRenew(accountId: string, server: string): void {
    this.begin({ send: () => this.api.renew(accountId), server, errorKeys: MISSKEY_RENEW_ERROR_KEYS });
  }

  clearRefusal(): void {
    if (this.phase() !== 'idle') return;
    this.refusalKey.set(null);
    this.refusalSeconds.set(null);
  }

  restart(): void {
    if (this.lastStart === null) return;
    this.begin(this.lastStart);
  }

  retryAfterConnectionProblem(): void {
    if (this.phase() !== 'connection-problem') return;
    this.failures.set(0);
    this.messageKey.set(null);
    this.nextPollAtMs = this.now();
    this.phase.set('waiting');
  }

  cancel(): void {
    const id = this.attemptId;
    const pending = id !== NO_ATTEMPT && (this.phase() === 'waiting' || this.phase() === 'connection-problem');
    this.stop();
    this.attemptId = NO_ATTEMPT;
    if (pending) {
      this.api.cancel(id).subscribe({ error: () => undefined });
      this.phase.set('idle');
    }
  }

  private begin(start: MisskeyStartCall): void {
    if (this.phase() === 'starting') return;
    this.cancel();
    this.lastStart = start;
    const generation = this.generation;
    this.phase.set('starting');
    this.completion.set(null);
    this.messageKey.set(null);
    this.refusalKey.set(null);
    this.refusalSeconds.set(null);
    this.failures.set(0);
    this.slowedDown.set(false);
    this.remainingSeconds.set(0);
    this.requestOpen.set(true);
    this.running.add(
      start.send().subscribe({
        next: (started) => this.onStarted(generation, started, start.server),
        error: (error: unknown) => this.onStartRefused(generation, error, start.errorKeys),
      }),
    );
  }

  private onStarted(generation: number, started: MisskeyAuthorisationStarted | null, server: string): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    const link = this.isUsable(started) ? safeMisskeyAuthorizeUrl(started.authorizeUrl, server) : null;
    if (link === null || started === null) {
      this.refuseUnusable(started);
      return;
    }
    const now = this.now();
    this.attemptId = started.authorisationId;
    this.intervalMs = this.intervalOf(started) * MILLISECONDS_PER_SECOND;
    this.deadlineMs = now + started.expiresInSeconds * MILLISECONDS_PER_SECOND;
    this.nextPollAtMs = now + this.intervalMs;
    this.authorizeLink.set(link);
    this.remainingSeconds.set(started.expiresInSeconds);
    this.phase.set('waiting');
    this.scheduleTick(generation);
  }

  private onStartRefused(generation: number, error: unknown, errorKeys: ErrorKeys): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    if (statusOf(error) === HttpStatus.UNAUTHORIZED) {
      this.phase.set('failed');
      return;
    }
    const refusal = misskeyRefusal(error, errorKeys);
    this.phase.set('idle');
    this.refusalKey.set(refusal.key);
    this.refusalSeconds.set(refusal.retryAfterSeconds);
  }

  private refuseUnusable(started: MisskeyAuthorisationStarted | null): void {
    const id = typeof started?.authorisationId === 'string' ? started.authorisationId : NO_ATTEMPT;
    if (id !== NO_ATTEMPT) this.api.cancel(id).subscribe({ error: () => undefined });
    this.phase.set('idle');
    this.refusalKey.set(MISSKEY_START_INVALID_KEY);
  }

  private pollWhenVisible(): void {
    if (this.document.visibilityState !== 'visible') return;
    if (this.phase() !== 'waiting' || this.requestOpen() || this.slowedDown()) return;
    this.poll(this.generation);
  }

  private scheduleTick(generation: number): void {
    this.running.add(this.wait(MILLISECONDS_PER_SECOND).subscribe(() => this.onTick(generation)));
  }

  private onTick(generation: number): void {
    if (generation !== this.generation) return;
    const now = this.now();
    this.remainingSeconds.set(Math.max(0, Math.ceil((this.deadlineMs - now) / MILLISECONDS_PER_SECOND)));
    if (now >= this.deadlineMs + this.intervalMs && !this.requestOpen()) {
      this.finish('failed', MISSKEY_EXPIRED_KEY);
      return;
    }
    if (this.phase() === 'waiting' && !this.requestOpen() && now >= this.nextPollAtMs) this.poll(generation);
    this.scheduleTick(generation);
  }

  private poll(generation: number): void {
    this.requestOpen.set(true);
    this.running.add(
      this.api.poll(this.attemptId).subscribe({
        next: (status) => this.onAnswer(generation, status),
        error: (error: unknown) => this.onFailure(generation, error),
      }),
    );
  }

  private onAnswer(generation: number, status: MisskeyAuthorisationStatus | null): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    this.failures.set(0);
    const state = typeof status?.state === 'string' ? status.state : '';
    if (state === 'pending') {
      this.slowedDown.set(false);
      this.nextPollAtMs = this.now() + this.intervalMs;
    } else if (state === 'rateLimited') {
      this.slowedDown.set(true);
      const waitMs = this.waitOf(status) * MILLISECONDS_PER_SECOND;
      this.nextPollAtMs = this.now() + Math.min(waitMs, Math.max(this.deadlineMs - this.now(), this.intervalMs));
    } else if ((state === 'created' || state === 'renewed') && typeof status?.accountId === 'string' && status.accountId !== '') {
      this.completion.set(status);
      this.finish('done', null);
      this.page.load();
    } else if (Object.hasOwn(MISSKEY_STATE_KEYS, state)) {
      this.finish('failed', MISSKEY_STATE_KEYS[state]);
    } else {
      this.finishAndRelease(MISSKEY_FAILED_KEY);
    }
  }

  private onFailure(generation: number, error: unknown): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) {
      this.finish('failed', null);
      return;
    }
    if (status === HttpStatus.NOT_FOUND) {
      this.finish('failed', MISSKEY_EXPIRED_KEY);
      return;
    }
    if (!isTransientStatus(status)) {
      this.finishAndRelease(errorKeyFor(status, {}));
      return;
    }
    const failures = this.failures() + 1;
    this.failures.set(failures);
    if (failures >= DEVICE_CODE_MAX_CONSECUTIVE_FAILURES) {
      this.phase.set('connection-problem');
      this.messageKey.set(status === HttpStatus.UNREACHABLE ? MISSKEY_CONNECTION_LOST_KEY : MISSKEY_SERVER_ERROR_KEY);
      return;
    }
    this.nextPollAtMs = this.now() + this.intervalMs;
  }

  private finishAndRelease(key: string): void {
    const id = this.attemptId;
    this.finish('failed', key);
    if (id !== NO_ATTEMPT) this.api.cancel(id).subscribe({ error: () => undefined });
  }

  private finish(phase: MisskeyAuthorisationPhase, key: string | null): void {
    this.stop();
    this.attemptId = NO_ATTEMPT;
    this.phase.set(phase);
    this.messageKey.set(key);
  }

  private stop(): void {
    this.generation += 1;
    this.running.unsubscribe();
    this.running = new Subscription();
    this.requestOpen.set(false);
    this.authorizeLink.set(null);
  }

  private isUsable(started: MisskeyAuthorisationStarted | null): started is MisskeyAuthorisationStarted {
    return (
      started !== null &&
      typeof started.authorisationId === 'string' &&
      started.authorisationId !== NO_ATTEMPT &&
      typeof started.authorizeUrl === 'string' &&
      Number.isFinite(started.expiresInSeconds) &&
      started.expiresInSeconds > 0 &&
      started.expiresInSeconds <= MAX_VALIDITY_SECONDS
    );
  }

  private intervalOf(started: MisskeyAuthorisationStarted): number {
    const seconds = Number.isFinite(started.pollIntervalSeconds) ? started.pollIntervalSeconds : DEVICE_CODE_DEFAULT_INTERVAL_SECONDS;
    return Math.min(Math.max(seconds, DEVICE_CODE_MIN_INTERVAL_SECONDS), DEVICE_CODE_MAX_INTERVAL_SECONDS);
  }

  private waitOf(status: MisskeyAuthorisationStatus | null): number {
    const given = status?.retryAfterSeconds;
    if (typeof given !== 'number' || !Number.isFinite(given) || given < MIN_RETRY_AFTER_SECONDS) return this.intervalMs / MILLISECONDS_PER_SECOND;
    return Math.min(given, MisskeyConstants.MAX_POLL_WAIT_SECONDS);
  }
}
