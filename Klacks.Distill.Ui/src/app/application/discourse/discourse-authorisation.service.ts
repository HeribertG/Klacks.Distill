// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Runs one Discourse device-code authorisation (a new forum or the renewal of a stored key): starts it, then ticks once a second
 * and, whenever the interval the API gave (1 to 60 seconds, five when it gives no usable number) is over, asks whether the owner
 * confirmed it in the forum, strictly one question at a time. One clock drives the countdown and the questions, so the shown time
 * and the asking never drift apart. pending keeps asking; rateLimited waits as long as the forum asked (at most 600 seconds, never
 * beyond the end of the attempt) and keeps asking; created and renewed end it as done and read the account list again; denied,
 * expired, alreadyExists, wrongAccount, scopeNotAllowed, failed and any word it does not know end it as failed with their own text
 * key; a 404 is expired; a 401 ends it without a text (the sign-in page takes over). Every other end that leaves the attempt
 * possibly open at the API (a refusal that is no passing disturbance, an answer with a state word it does not know or a created or
 * renewed answer without an account) also sends the DELETE, errors swallowed, so the attempt does not keep one of the three
 * places the server allows; a final word of the forum, a 404 and a 401 send none. Passing failures are counted: after three in a
 * row it stops asking and says that Distill is not reachable (status 0) or reported an error, until retryAfterConnectionProblem();
 * the countdown goes on. It stops locally one interval after the end of the time, when no question is open. A start that is
 * refused goes back to idle with refusalKey (and refusalSeconds for a 429); a start answer that cannot be used (no id, code or link,
 * or a time of zero or over 30 minutes) is refused the same way and its id, if there is one, is cancelled. Every request carries a
 * generation number, so the answer of an earlier attempt is dropped. cancel() sends the DELETE for an attempt that is still
 * pending (a start that is still in flight when the service ends cannot be cancelled: its id is not known yet, so such an
 * attempt keeps its place until the server's own time limit runs out; only a limit on the server could close that gap), outside every lifetime (the data service is provided in root and its subscription is not tied to this service), so it
 * reaches the API also when the dialog ends (clearRefusal() wipes a shown start refusal while nothing runs); it is sent once, never after a final state, and also when this service is destroyed.
 * When the browser tab becomes visible again while the service waits and no question is open and the forum has not asked to
 * slow down, it asks at once instead of at the next interval, because background tabs run their timers late and the forum
 * keeps the confirmed answer only about a minute; the listener is removed when the service is destroyed.
 * @param phase - Where the authorisation stands
 * @param started - Code, link and timing from the API; null before the start answered
 * @param completion - The answer that created or renewed the account; null before
 * @param messageKey - i18n key of the final or problem text; null while waiting and after a 401
 * @param refusalKey - i18n key of why the last start was refused; null when it was not
 * @param refusalSeconds - The wait a 429 named; null otherwise
 * @param failures - Passing failures in a row
 * @param requestOpen - True while a start or a poll request has not been answered
 * @param remainingSeconds - Seconds until the code runs out, never below zero
 * @param slowedDown - True while the forum has asked to ask less often
 */
import { DOCUMENT } from '@angular/common';
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Subscription } from 'rxjs';
import { DiscourseConstants } from '../../domain/constants/discourse.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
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
import { DiscourseAuthorisationStarted } from '../../domain/models/discourse/discourse-authorisation-started.interface';
import { DiscourseAuthorisationStatus } from '../../domain/models/discourse/discourse-authorisation-status.interface';
import { StartDiscourseAuthorisationRequest } from '../../domain/models/discourse/start-discourse-authorisation-request.interface';
import { DataDiscourseAccountsService } from '../../infrastructure/api/data-discourse-accounts.service';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { isTransientStatus, statusOf } from '../shared/http-status.helper';
import { DiscourseAuthorisationPhase } from './discourse-authorisation-phase.type';
import { DiscourseStartCall } from './discourse-start-call.interface';
import { discourseRefusal } from './discourse-refusal.helper';
import {
  DISCOURSE_CONNECTION_LOST_KEY,
  DISCOURSE_EXPIRED_KEY,
  DISCOURSE_FAILED_KEY,
  DISCOURSE_RENEW_ERROR_KEYS,
  DISCOURSE_SERVER_ERROR_KEY,
  DISCOURSE_START_ERROR_KEYS,
  DISCOURSE_START_INVALID_KEY,
  DISCOURSE_STATE_KEYS,
} from './discourse-text-keys.constants';

type ErrorKeys = Readonly<Partial<Record<number, string>>>;

const MAX_VALIDITY_SECONDS = DEVICE_CODE_MAX_VALIDITY_MINUTES * SECONDS_PER_MINUTE;
const NO_ATTEMPT = '';

@Injectable()
export class DiscourseAuthorisationService {
  private readonly api = inject(DataDiscourseAccountsService);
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
  private lastStart: DiscourseStartCall | null = null;

  readonly phase = signal<DiscourseAuthorisationPhase>('idle');
  readonly started = signal<DiscourseAuthorisationStarted | null>(null);
  readonly completion = signal<DiscourseAuthorisationStatus | null>(null);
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

  startNew(request: StartDiscourseAuthorisationRequest): void {
    this.begin({ send: () => this.api.start(request), errorKeys: DISCOURSE_START_ERROR_KEYS });
  }

  startRenew(accountId: string): void {
    this.begin({ send: () => this.api.renew(accountId), errorKeys: DISCOURSE_RENEW_ERROR_KEYS });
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

  private begin(start: DiscourseStartCall): void {
    if (this.phase() === 'starting') return;
    this.cancel();
    this.lastStart = start;
    const generation = this.generation;
    this.phase.set('starting');
    this.started.set(null);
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
        next: (started) => this.onStarted(generation, started),
        error: (error: unknown) => this.onStartRefused(generation, error, start.errorKeys),
      }),
    );
  }

  private onStarted(generation: number, started: DiscourseAuthorisationStarted | null): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    if (!this.isUsable(started)) {
      this.refuseUnusable(started);
      return;
    }
    const now = this.now();
    this.attemptId = started.authorisationId;
    this.intervalMs = this.intervalOf(started) * MILLISECONDS_PER_SECOND;
    this.deadlineMs = now + started.expiresInSeconds * MILLISECONDS_PER_SECOND;
    this.nextPollAtMs = now + this.intervalMs;
    this.started.set(started);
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
    const refusal = discourseRefusal(error, errorKeys);
    this.phase.set('idle');
    this.refusalKey.set(refusal.key);
    this.refusalSeconds.set(refusal.retryAfterSeconds);
  }

  private refuseUnusable(started: DiscourseAuthorisationStarted | null): void {
    const id = typeof started?.authorisationId === 'string' ? started.authorisationId : NO_ATTEMPT;
    if (id !== NO_ATTEMPT) this.api.cancel(id).subscribe({ error: () => undefined });
    this.phase.set('idle');
    this.refusalKey.set(DISCOURSE_START_INVALID_KEY);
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
      this.finish('failed', DISCOURSE_EXPIRED_KEY);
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

  private onAnswer(generation: number, status: DiscourseAuthorisationStatus | null): void {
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
    } else if (Object.hasOwn(DISCOURSE_STATE_KEYS, state)) {
      this.finish('failed', DISCOURSE_STATE_KEYS[state]);
    } else {
      this.finishAndRelease(DISCOURSE_FAILED_KEY);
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
      this.finish('failed', DISCOURSE_EXPIRED_KEY);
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
      this.messageKey.set(status === HttpStatus.UNREACHABLE ? DISCOURSE_CONNECTION_LOST_KEY : DISCOURSE_SERVER_ERROR_KEY);
      return;
    }
    this.nextPollAtMs = this.now() + this.intervalMs;
  }

  private finishAndRelease(key: string): void {
    const id = this.attemptId;
    this.finish('failed', key);
    if (id !== NO_ATTEMPT) this.api.cancel(id).subscribe({ error: () => undefined });
  }

  private finish(phase: DiscourseAuthorisationPhase, key: string | null): void {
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
  }

  private isUsable(started: DiscourseAuthorisationStarted | null): started is DiscourseAuthorisationStarted {
    return (
      started !== null &&
      typeof started.authorisationId === 'string' &&
      started.authorisationId !== NO_ATTEMPT &&
      typeof started.userCode === 'string' &&
      started.userCode !== '' &&
      typeof started.activationUrl === 'string' &&
      started.activationUrl !== '' &&
      Number.isFinite(started.expiresInSeconds) &&
      started.expiresInSeconds > 0 &&
      started.expiresInSeconds <= MAX_VALIDITY_SECONDS
    );
  }

  private intervalOf(started: DiscourseAuthorisationStarted): number {
    const seconds = Number.isFinite(started.pollIntervalSeconds) ? started.pollIntervalSeconds : DEVICE_CODE_DEFAULT_INTERVAL_SECONDS;
    return Math.min(Math.max(seconds, DEVICE_CODE_MIN_INTERVAL_SECONDS), DEVICE_CODE_MAX_INTERVAL_SECONDS);
  }

  private waitOf(status: DiscourseAuthorisationStatus | null): number {
    const given = status?.retryAfterSeconds;
    if (typeof given !== 'number' || !Number.isFinite(given) || given < MIN_RETRY_AFTER_SECONDS) return this.intervalMs / MILLISECONDS_PER_SECOND;
    return Math.min(given, DiscourseConstants.MAX_POLL_WAIT_SECONDS);
  }
}
