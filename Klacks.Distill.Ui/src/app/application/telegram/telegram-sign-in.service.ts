// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Runs one Telegram sign-in in steps for the dialog that provides it.
 * - requestCode starts it (new account or renewal).
 * - submitCode and submitPassword send what the user typed.
 * - resendCode asks for a new code once the countdown has run out, and never after Telegram said it has no further way to
 *   deliver one.
 * - abandon cancels a sign-in that Distill still holds.
 * - restart cancels and starts afresh.
 * - clearProblem removes the last sentence while no sign-in waits (the user moved to another screen).
 * One request runs at a time. Every request carries a generation number, so the answer of a request that was stopped is
 * dropped. A failed answer becomes a TelegramFailure (telegramFailure, the table of the 1g2 plan), and its effect moves the
 * phase. Whether the server still holds the sign-in comes from the answer (TelegramFailure.ended, read from X-Distill-Sign-In);
 * this service never counts tries. The code, the password, the api_hash and the phone number only pass through these methods
 * into the request body; this service keeps none of them. The resend countdown starts at the resendAfterSeconds of the start
 * answer and of every resend answer (none when that value is missing or out of range), and a 429 of the resend replaces it with
 * the server's wait; it ticks through WAIT and CLOCK. An expiry that is missing, unreadable, past or more than 660 seconds ahead
 * is refused (the sign-in is cancelled), and when the expiry passes while no request is open the sign-in is cancelled as
 * expired. A start answer with a non-empty signInId but an unusable rest is unclear and keeps the id, so leaving cancels it. A cancel is subscribed outside every lifetime, so it reaches the server also when the dialog or the page ends; it is
 * sent at most once per sign-in, never after the account was created or renewed, never after an answer that ended the sign-in,
 * always when an answer ends the dialog's sign-in while the server still waits, and also when the service ends. After a
 * created or renewed account, after an unclear or final outcome and after a restart whose session may remain at Telegram the
 * page list is read again.
 * @param phase - Where the sign-in stands: ready (no sign-in waits), code, password, done, unclear, final or session-ended
 * @param started - signInId, delivery and expiry of the waiting sign-in; null when none waits
 * @param completed - The created or renewed account; null before
 * @param remoteLogout - For a renewal, whether Distill ended the session it replaced (none for a new account)
 * @param problem - The last failure; null when there is none
 * @param requestOpen - True while a request has not been answered
 * @param resent - True after a new code was sent, until the next request
 * @param resendSeconds - Seconds until a new code may be asked for; 0 when it may
 * @param noFurtherDelivery - True after Telegram said it has no further way to deliver a code; no resend for this sign-in
 */
import { HttpResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { Observable, Subscription } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { REMOTE_LOGOUT_HEADER_NAME } from '../../domain/constants/request-header.constants';
import { TelegramConstants } from '../../domain/constants/telegram.constants';
import { MILLISECONDS_PER_SECOND } from '../../domain/constants/time.constants';
import { parseTimestamp } from '../../domain/helpers/date-format.helper';
import { remoteLogoutOf } from '../../domain/helpers/remote-logout.helper';
import {
  isTelegramSignInCompleted,
  isTelegramSignInStarted,
  resendAfterSecondsOf,
  telegramSignInIdOf,
} from '../../domain/helpers/telegram-answer-body.helper';
import { RemoteLogout } from '../../domain/models/telegram/remote-logout.type';
import { TelegramSignInCompleted } from '../../domain/models/telegram/telegram-sign-in-completed.interface';
import { TelegramSignInStarted } from '../../domain/models/telegram/telegram-sign-in-started.interface';
import { DataTelegramSignInsService } from '../../infrastructure/api/data-telegram-sign-ins.service';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { TelegramFailure } from './telegram-failure.interface';
import { telegramFailure } from './telegram-failure.helper';
import { TelegramRoute } from './telegram-route.type';
import { TelegramSignInPhase } from './telegram-sign-in-phase.type';
import { TelegramSignInStart } from './telegram-sign-in-start.type';
import {
  TELEGRAM_CLOCK_KEY,
  TELEGRAM_EXPIRED_KEY,
  TELEGRAM_UNCLEAR_KEY,
  TELEGRAM_UNCLEAR_RENEWAL_KEY,
} from './telegram-text-keys.constants';

const MAX_VALIDITY_MS = (TelegramConstants.SIGN_IN_LIFETIME_SECONDS + TelegramConstants.EXPIRY_GRACE_SECONDS) * MILLISECONDS_PER_SECOND;
const NO_WAIT_SECONDS = 0;

const localFailure = (key: string, effect: TelegramFailure['effect']): TelegramFailure => ({
  key,
  effect,
  returnTo: 'phone',
  retryAfterSeconds: null,
  devicesHint: false,
  refusal: null,
  ended: false,
});

@Injectable()
export class TelegramSignInService {
  private readonly api = inject(DataTelegramSignInsService);
  private readonly page = inject(MailboxesPageService);
  private readonly wait = inject(WAIT);
  private readonly clock = inject(CLOCK);
  private generation = 0;
  private request = new Subscription();
  private ticker = new Subscription();
  private pendingId: string | null = null;
  private renewing = false;
  private readonly nowMs = signal(0);
  private readonly resendAtMs = signal(0);

  readonly phase = signal<TelegramSignInPhase>('ready');
  readonly started = signal<TelegramSignInStarted | null>(null);
  readonly completed = signal<TelegramSignInCompleted | null>(null);
  readonly remoteLogout = signal<RemoteLogout>('none');
  readonly problem = signal<TelegramFailure | null>(null);
  readonly requestOpen = signal(false);
  readonly resent = signal(false);
  readonly noFurtherDelivery = signal(false);
  readonly resendSeconds = computed(() =>
    Math.max(NO_WAIT_SECONDS, Math.ceil((this.resendAtMs() - this.nowMs()) / MILLISECONDS_PER_SECOND)),
  );

  constructor() {
    inject(DestroyRef).onDestroy(() => {
      this.abandon();
      this.stop();
    });
  }

  requestCode(start: TelegramSignInStart): void {
    if (this.requestOpen() || this.phase() === 'done') return;
    this.abandon();
    this.reset();
    this.renewing = start.mode === 'renew';
    const route: TelegramRoute = start.mode === 'new' ? 'start' : 'renew';
    const request$ = start.mode === 'new' ? this.api.start(start.body) : this.api.renew(start.accountId, start.body);
    this.send(request$, route, (response) => this.onCodeRequested(response));
  }

  submitCode(code: string): void {
    const id = this.pendingId;
    if (this.requestOpen() || this.phase() !== 'code' || id === null) return;
    this.send(this.api.submitCode(id, { code }), 'code', (response) => this.onSubmitted(response));
  }

  resendCode(): void {
    const id = this.pendingId;
    if (this.requestOpen() || this.phase() !== 'code' || id === null || this.resendSeconds() > NO_WAIT_SECONDS || this.noFurtherDelivery()) return;
    this.send(this.api.resendCode(id), 'resend', (response) => {
      this.startCountdown(resendAfterSecondsOf(response.body));
      this.resent.set(true);
    });
  }

  submitPassword(password: string): void {
    const id = this.pendingId;
    if (this.requestOpen() || this.phase() !== 'password' || id === null) return;
    this.send(this.api.submitPassword(id, { password }), 'password', (response) => this.onSubmitted(response));
  }

  restart(): void {
    this.abandon();
    this.stop();
    this.reset();
  }

  clearProblem(): void {
    if (this.phase() === 'ready') this.problem.set(null);
  }

  abandon(): void {
    const id = this.pendingId;
    if (id === null) return;
    this.pendingId = null;
    this.api.cancel(id).subscribe({ error: () => undefined });
  }

  stop(): void {
    this.generation += 1;
    this.request.unsubscribe();
    this.request = new Subscription();
    this.stopTicking();
    this.requestOpen.set(false);
  }

  private send(request$: Observable<HttpResponse<unknown>>, route: TelegramRoute, onAnswer: (response: HttpResponse<unknown>) => void): void {
    const generation = this.generation;
    this.requestOpen.set(true);
    this.problem.set(null);
    this.resent.set(false);
    this.request = request$.subscribe({
      next: (response) => {
        if (generation !== this.generation) return;
        this.requestOpen.set(false);
        onAnswer(response);
      },
      error: (error: unknown) => {
        if (generation !== this.generation) return;
        this.requestOpen.set(false);
        this.apply(telegramFailure(route, error));
      },
    });
  }

  private onCodeRequested(response: HttpResponse<unknown>): void {
    const body = response.body;
    if (!isTelegramSignInStarted(body)) {
      this.pendingId = telegramSignInIdOf(body);
      this.onSubmitted(response);
      return;
    }
    this.pendingId = body.signInId;
    if (!this.hasUsableExpiry(body.expiresUtc)) {
      this.apply(localFailure(TELEGRAM_CLOCK_KEY, 'restart'));
      return;
    }
    this.started.set({ signInId: body.signInId, codeDelivery: body.codeDelivery, expiresUtc: body.expiresUtc });
    this.phase.set('code');
    this.startCountdown(resendAfterSecondsOf(body));
    this.startTicking();
  }

  private startCountdown(seconds: number | null): void {
    const now = this.clock();
    this.nowMs.set(now);
    this.resendAtMs.set(now + (seconds ?? NO_WAIT_SECONDS) * MILLISECONDS_PER_SECOND);
  }

  private onSubmitted(response: HttpResponse<unknown>): void {
    if (response.status === HttpStatus.ACCEPTED) {
      this.phase.set('password');
      return;
    }
    const body = response.body;
    if (!isTelegramSignInCompleted(body)) {
      this.apply(localFailure(TELEGRAM_UNCLEAR_KEY, 'unclear'));
      return;
    }
    this.pendingId = null;
    this.stopTicking();
    this.completed.set(body);
    this.remoteLogout.set(remoteLogoutOf(response.headers.get(REMOTE_LOGOUT_HEADER_NAME)));
    this.phase.set('done');
    this.reloadPage();
  }

  private reloadPage(): void {
    if (!this.page.gone()) this.page.load();
  }

  private apply(failure: TelegramFailure): void {
    switch (failure.effect) {
      case 'session-ended':
        this.pendingId = null;
        this.stop();
        this.problem.set(null);
        this.phase.set('session-ended');
        return;
      case 'stay':
        this.problem.set(failure);
        if (failure.refusal === 'NoFurtherDelivery') this.noFurtherDelivery.set(true);
        if (failure.retryAfterSeconds !== null) this.startCountdown(failure.retryAfterSeconds);
        return;
      case 'password':
        this.problem.set(failure);
        this.phase.set('password');
        return;
      case 'code':
        this.problem.set(failure);
        this.phase.set('code');
        return;
      case 'unclear':
        this.stopTicking();
        this.problem.set(this.renewing && failure.key === TELEGRAM_UNCLEAR_KEY ? { ...failure, key: TELEGRAM_UNCLEAR_RENEWAL_KEY } : failure);
        this.phase.set('unclear');
        this.reloadPage();
        return;
      case 'final':
        this.endSignIn(failure);
        this.phase.set('final');
        this.reloadPage();
        return;
      case 'restart':
        this.endSignIn(failure);
        this.started.set(null);
        this.phase.set('ready');
        if (failure.devicesHint) this.reloadPage();
        return;
    }
  }

  private endSignIn(failure: TelegramFailure): void {
    if (!failure.ended) this.abandon();
    this.pendingId = null;
    this.stopTicking();
    this.problem.set(failure);
  }

  private reset(): void {
    this.phase.set('ready');
    this.started.set(null);
    this.completed.set(null);
    this.remoteLogout.set('none');
    this.problem.set(null);
    this.resent.set(false);
    this.noFurtherDelivery.set(false);
  }

  private startTicking(): void {
    this.stopTicking();
    this.tick(this.generation);
  }

  private tick(generation: number): void {
    this.nowMs.set(this.clock());
    if (this.expiredWhileIdle()) {
      this.apply(localFailure(TELEGRAM_EXPIRED_KEY, 'restart'));
      return;
    }
    this.ticker = this.wait(TelegramConstants.TICK_MILLISECONDS).subscribe(() => {
      if (generation === this.generation) this.tick(generation);
    });
  }

  private stopTicking(): void {
    this.ticker.unsubscribe();
    this.ticker = new Subscription();
  }

  private expiredWhileIdle(): boolean {
    const started = this.started();
    if (started === null || this.requestOpen()) return false;
    const expires = parseTimestamp(started.expiresUtc);
    return expires === null || this.nowMs() >= expires.getTime();
  }

  private hasUsableExpiry(expiresUtc: string): boolean {
    const expires = parseTimestamp(expiresUtc);
    if (expires === null) return false;
    const remaining = expires.getTime() - this.clock();
    return remaining > 0 && remaining <= MAX_VALIDITY_MS;
  }
}
