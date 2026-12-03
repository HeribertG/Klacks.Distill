// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Runs one link of a WhatsApp or Signal account (a new account or the re-link of a stored one): starts it, then ticks once a second
 * for the countdown and asks for the state of the link every two seconds, strictly one question at a time. The countdown runs from
 * the moment the start was answered over the link time of the network (180 s WhatsApp, 130 s Signal), on the browser's own clock;
 * the end time of a poll answer belongs to the current QR step and never changes it. Waiting shows nothing to scan; Step hands on the
 * QR string or the pairing code (step); Done ends it with the account and reads nothing more; Failed ends it with the text key of its
 * reason; a phase or reason it does not know ends it with the general failure text and sends the cancel. A 404 means the link is gone
 * (ended more than a minute ago); a 401 ends it without a text (the sign-in page takes over). Passing failures are counted: after
 * three in a row it stops asking and says that Distill is not reachable or reported an error, until retryAfterConnectionProblem().
 * When the time is over (plus one poll interval) and no question is open, it ends as expired and sends the cancel, so the one link
 * place of the API is given back. The start has its own time limit and the cancel one of 10 s plus a buffer; a request that runs
 * out is handled like one that did not arrive, so the dialog is never locked. cancel() stops the questions at once and sends the cancel; the API may need up to 10 s for it
 * (when the phone already linked the device, it unlinks it again), so the phase stays "cancelling" until the API answered, then
 * goes back to idle. When this service ends while a link runs, it sends the cancel outside every lifetime (the data service lives in
 * root), so it reaches the API also when the dialog is gone; a start still in flight then cannot be cancelled (its id is not known),
 * and the API ends it at its own expiry.
 * The link data is a secret while it is valid: step holds the QR string or the pairing code only while the phase is Step and is
 * cleared on every other answer, on every end, on cancel and when the service ends; it is never logged and never kept elsewhere.
 * Every request carries a generation number, so the answer of an earlier link is dropped.
 * @param phase - Where the link stands
 * @param step - The QR string or pairing code of the current step; null outside the phase Step
 * @param completion - The account the link produced; null before Done
 * @param messageKey - i18n key of the final or problem text; null while waiting and after a 401
 * @param refusalKey - i18n key of why the last start was refused; null when it was not
 * @param failures - Passing failures in a row
 * @param requestOpen - True while a start or a state question has not been answered
 * @param remainingSeconds - Seconds until the link runs out, never below zero
 * @param pending - True while a link runs (waiting, step or a connection problem), so a cancel is needed to end it
 */
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Observable, race, Subscription, switchMap, throwError } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { LINK_SECONDS_BY_NETWORK, LinkedDeviceConstants } from '../../domain/constants/linked-devices.constants';
import { DEVICE_CODE_MAX_CONSECUTIVE_FAILURES } from '../../domain/constants/polling.constants';
import { MILLISECONDS_PER_SECOND } from '../../domain/constants/time.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { isStartedLink, linkStepOf } from '../../domain/helpers/linked-device-answer.helper';
import { LinkStatus } from '../../domain/models/linked-devices/link-status.interface';
import { LinkStep } from '../../domain/models/linked-devices/link-step.interface';
import { LinkedDeviceNetwork } from '../../domain/models/linked-devices/linked-device-network.type';
import { RelinkRequest } from '../../domain/models/linked-devices/relink-request.interface';
import { StartLinkRequest } from '../../domain/models/linked-devices/start-link-request.interface';
import { StartedLink } from '../../domain/models/linked-devices/started-link.interface';
import { DataLinkedDevicesService } from '../../infrastructure/api/data-linked-devices.service';
import { CLOCK } from '../polling/clock.token';
import { REQUEST_TIME_LIMIT } from '../polling/request-time-limit.token';
import { WAIT } from '../polling/wait.token';
import { isTransientStatus, statusOf } from '../shared/http-status.helper';
import { LinkedDeviceLinkCompletion } from './linked-device-link-completion.interface';
import { LinkedDeviceLinkPhase } from './linked-device-link-phase.type';
import { linkStartRefusalKey } from './linked-device-refusal.helper';
import {
  LINK_CONNECTION_LOST_KEY,
  LINK_FAILURE_KEYS,
  LINK_GONE_KEY,
  LINK_EXPIRED_KEY,
  LINK_SERVER_ERROR_KEY,
  LINK_START_ERROR_KEYS,
  LINK_START_INVALID_KEY,
  LINK_UNKNOWN_FAILURE_KEY,
  RELINK_START_ERROR_KEYS,
} from './linked-device-text-keys.constants';

type ErrorKeys = Readonly<Partial<Record<number, string>>>;

const NO_LINK = '';
const PENDING_PHASES: readonly LinkedDeviceLinkPhase[] = ['waiting', 'step', 'connection-problem'];
const START_TIMEOUT_MS = LinkedDeviceConstants.START_TIMEOUT_SECONDS * MILLISECONDS_PER_SECOND;
const TIME_LIMIT_MESSAGE = 'The request got no answer in time.';
const CANCEL_TIMEOUT_MS = (LinkedDeviceConstants.CANCEL_MAX_SECONDS + LinkedDeviceConstants.CANCEL_TIMEOUT_BUFFER_SECONDS) * MILLISECONDS_PER_SECOND;

@Injectable()
export class LinkedDeviceLinkService {
  private readonly api = inject(DataLinkedDevicesService);
  private readonly wait = inject(WAIT);
  private readonly now = inject(CLOCK);
  private readonly limit = inject(REQUEST_TIME_LIMIT);
  private generation = 0;
  private running = new Subscription();
  private linkId = NO_LINK;
  private deadlineMs = 0;
  private nextPollAtMs = 0;

  readonly phase = signal<LinkedDeviceLinkPhase>('idle');
  readonly step = signal<LinkStep | null>(null);
  readonly completion = signal<LinkedDeviceLinkCompletion | null>(null);
  readonly messageKey = signal<string | null>(null);
  readonly refusalKey = signal<string | null>(null);
  readonly failures = signal(0);
  readonly requestOpen = signal(false);
  readonly remainingSeconds = signal(0);
  readonly pending = computed(() => PENDING_PHASES.includes(this.phase()));

  constructor() {
    inject(DestroyRef).onDestroy(() => this.release());
  }

  startNew(request: StartLinkRequest): void {
    this.begin(request.network, this.api.start(request), LINK_START_ERROR_KEYS);
  }

  startRelink(accountId: string, network: LinkedDeviceNetwork, request: RelinkRequest): void {
    this.begin(network, this.api.relink(accountId, request), RELINK_START_ERROR_KEYS);
  }

  clearRefusal(): void {
    if (this.phase() === 'idle') this.refusalKey.set(null);
  }

  retryAfterConnectionProblem(): void {
    if (this.phase() !== 'connection-problem') return;
    this.failures.set(0);
    this.messageKey.set(null);
    this.nextPollAtMs = this.now();
    this.phase.set('waiting');
  }

  cancel(): void {
    const id = this.linkId;
    if (id === NO_LINK || !this.pending()) return;
    this.stop();
    this.linkId = NO_LINK;
    this.phase.set('cancelling');
    const generation = this.generation;
    const settle = (): void => {
      if (generation === this.generation && this.phase() === 'cancelling') this.phase.set('idle');
    };
    this.sendCancel(id).subscribe({ next: settle, complete: settle, error: settle });
  }

  private release(): void {
    const id = this.linkId;
    const pending = id !== NO_LINK && this.pending();
    this.stop();
    this.linkId = NO_LINK;
    if (pending) this.sendCancel(id).subscribe({ error: () => undefined });
  }

  private sendCancel(id: string): Observable<void> {
    return this.limited(this.api.cancel(id), CANCEL_TIMEOUT_MS);
  }

  private limited<TAnswer>(request: Observable<TAnswer>, milliseconds: number): Observable<TAnswer> {
    return race(request, this.limit(milliseconds).pipe(switchMap(() => throwError(() => new Error(TIME_LIMIT_MESSAGE)))));
  }

  private begin(network: LinkedDeviceNetwork, send: Observable<StartedLink>, errorKeys: ErrorKeys): void {
    if (this.phase() === 'starting' || this.phase() === 'cancelling') return;
    this.release();
    const generation = this.generation;
    this.phase.set('starting');
    this.completion.set(null);
    this.messageKey.set(null);
    this.refusalKey.set(null);
    this.failures.set(0);
    this.remainingSeconds.set(0);
    this.requestOpen.set(true);
    this.running.add(
      this.limited(send, START_TIMEOUT_MS).subscribe({
        next: (started) => this.onStarted(generation, network, started),
        error: (error: unknown) => this.onStartRefused(generation, error, errorKeys),
      }),
    );
  }

  private onStarted(generation: number, network: LinkedDeviceNetwork, started: unknown): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    if (!isStartedLink(started)) {
      this.phase.set('idle');
      this.refusalKey.set(LINK_START_INVALID_KEY);
      return;
    }
    const now = this.now();
    const seconds = LINK_SECONDS_BY_NETWORK[network];
    this.linkId = started.linkId;
    this.deadlineMs = now + seconds * MILLISECONDS_PER_SECOND;
    this.nextPollAtMs = now;
    this.remainingSeconds.set(seconds);
    this.phase.set('waiting');
    this.poll(generation);
    this.scheduleTick(generation);
  }

  private onStartRefused(generation: number, error: unknown, errorKeys: ErrorKeys): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    if (statusOf(error) === HttpStatus.UNAUTHORIZED) {
      this.phase.set('failed');
      return;
    }
    this.phase.set('idle');
    this.refusalKey.set(linkStartRefusalKey(error, errorKeys));
  }

  private scheduleTick(generation: number): void {
    this.running.add(this.wait(MILLISECONDS_PER_SECOND).subscribe(() => this.onTick(generation)));
  }

  private onTick(generation: number): void {
    if (generation !== this.generation) return;
    const now = this.now();
    this.remainingSeconds.set(Math.max(0, Math.ceil((this.deadlineMs - now) / MILLISECONDS_PER_SECOND)));
    if (now >= this.deadlineMs + LinkedDeviceConstants.POLL_INTERVAL_MS && !this.requestOpen()) {
      this.finishAndRelease(LINK_EXPIRED_KEY);
      return;
    }
    const asking = this.phase() === 'waiting' || this.phase() === 'step';
    if (asking && !this.requestOpen() && now >= this.nextPollAtMs) this.poll(generation);
    this.scheduleTick(generation);
  }

  private poll(generation: number): void {
    this.requestOpen.set(true);
    this.running.add(
      this.api.status(this.linkId).subscribe({
        next: (status) => this.onStatus(generation, status),
        error: (error: unknown) => this.onFailure(generation, error),
      }),
    );
  }

  private onStatus(generation: number, status: LinkStatus | null): void {
    if (generation !== this.generation) return;
    this.requestOpen.set(false);
    this.failures.set(0);
    this.nextPollAtMs = this.now() + LinkedDeviceConstants.POLL_INTERVAL_MS;
    switch (status?.phase) {
      case 'Waiting':
        this.step.set(null);
        this.phase.set('waiting');
        return;
      case 'Step':
        this.showStep(linkStepOf(status));
        return;
      case 'Done':
        this.complete(status);
        return;
      case 'Failed':
        this.finish('failed', this.failureKeyOf(status));
        return;
      default:
        this.finishAndRelease(LINK_UNKNOWN_FAILURE_KEY);
    }
  }

  private showStep(step: LinkStep | null): void {
    this.step.set(step);
    this.phase.set(step === null ? 'waiting' : 'step');
  }

  private complete(status: LinkStatus): void {
    const accountId = status.accountId;
    if (typeof accountId !== 'string' || accountId === '') {
      this.finishAndRelease(LINK_UNKNOWN_FAILURE_KEY);
      return;
    }
    this.completion.set({ accountId, renewed: status.renewed === true });
    this.finish('done', null);
  }

  private failureKeyOf(status: LinkStatus): string {
    const reason = status.reason;
    return reason !== null && Object.hasOwn(LINK_FAILURE_KEYS, reason) ? LINK_FAILURE_KEYS[reason] : LINK_UNKNOWN_FAILURE_KEY;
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
      this.finish('failed', LINK_GONE_KEY);
      return;
    }
    if (!isTransientStatus(status)) {
      this.finishAndRelease(errorKeyFor(status, {}));
      return;
    }
    const failures = this.failures() + 1;
    this.failures.set(failures);
    this.nextPollAtMs = this.now() + LinkedDeviceConstants.POLL_INTERVAL_MS;
    if (failures >= DEVICE_CODE_MAX_CONSECUTIVE_FAILURES) {
      this.step.set(null);
      this.phase.set('connection-problem');
      this.messageKey.set(status === HttpStatus.UNREACHABLE ? LINK_CONNECTION_LOST_KEY : LINK_SERVER_ERROR_KEY);
    }
  }

  private finishAndRelease(key: string): void {
    const id = this.linkId;
    this.finish('failed', key);
    if (id !== NO_LINK) this.sendCancel(id).subscribe({ error: () => undefined });
  }

  private finish(phase: LinkedDeviceLinkPhase, key: string | null): void {
    this.stop();
    this.linkId = NO_LINK;
    this.phase.set(phase);
    this.messageKey.set(key);
  }

  private stop(): void {
    this.generation += 1;
    this.running.unsubscribe();
    this.running = new Subscription();
    this.requestOpen.set(false);
    this.step.set(null);
  }
}
