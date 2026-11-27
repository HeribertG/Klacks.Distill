// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * State of the run page: starts a pass in the background, reads the pipeline status, and while a pass runs reads it again
 * every three seconds (a newer read replaces an older one). Polling happens only while the page shows "running" or
 * "checking": three failed reads in a row make the status "unknown" and end the polling, so the page never claims a pass
 * is running or finished when it cannot know. A start remembers the time just before it was sent; once the pass has
 * stopped, a last pass that began at or after that time is the result, anything else means "no result for this pass"
 * (a pass that fails before it really begins is not recorded). The mailboxes are read again when a pass has ended. A 401
 * ends the polling (the sign-in page takes over); polling and open reads end with the page.
 * @param status - Last status the API reported
 * @param accounts - The mailboxes with their last sync and last error
 * @param statusUnknown - True after three failed status reads in a row
 * @param failures - Failed status reads in a row
 * @param starting - True while the start request is open
 * @param errorKey - i18n key of the error of the last start; null when there is none
 * @param noticeKey - i18n key of a hint (a pass was already running); not an error
 * @param running - True only while the last known status says running and the status is not unknown
 * @param phase - What the status text says: checking, running, idle or unknown
 * @param passResult - Whether the pass this page started has a result, none (not started here), result or no-result
 * @param startDisabled - True while a start must not be sent
 */
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, finalize, map, Observable, of, Subject, Subscription, switchMap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { RUN_STATUS_MAX_CONSECUTIVE_FAILURES, RUN_STATUS_POLL_INTERVAL_MS } from '../../domain/constants/polling.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../shared/http-status.helper';
import { passResultFor } from '../../domain/helpers/pass-result.helper';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { PassResult } from '../../domain/models/pipeline/pass-result.type';
import { PipelineStatus } from '../../domain/models/pipeline/pipeline-status.interface';
import { DataPipelineService } from '../../infrastructure/api/data-pipeline.service';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { LoadedResource } from '../shared/loaded-resource';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { ALREADY_RUNNING_NOTICE_KEY } from './run-text-keys.constants';
import { RunPhase } from './run-phase.type';

type StatusAnswer = { readonly ok: true; readonly status: PipelineStatus } | { readonly ok: false; readonly httpStatus: number };

@Injectable()
export class RunPageService {
  private readonly pipelineApi = inject(DataPipelineService);
  private readonly accountsApi = inject(DataSourceAccountsService);
  private readonly wait = inject(WAIT);
  private readonly clock = inject(CLOCK);
  private readonly destroyRef = inject(DestroyRef);
  private readonly reads = new Subject<void>();
  private pendingWait: Subscription = Subscription.EMPTY;
  private readonly startMarkerMs = signal<number | null>(null);
  private readonly awaitingStart = signal(false);

  private readonly statusState = signal<PipelineStatus | null>(null);
  readonly accounts = new LoadedResource<readonly SourceAccountSummary[]>(() => this.accountsApi.list(), [], this.destroyRef);
  private readonly statusUnknownState = signal(false);
  private readonly failuresState = signal(0);
  private readonly readingState = signal(false);
  private readonly startingState = signal(false);
  private readonly errorKeyState = signal<string | null>(null);
  private readonly noticeKeyState = signal<string | null>(null);
  readonly status = this.statusState.asReadonly();
  readonly statusUnknown = this.statusUnknownState.asReadonly();
  readonly failures = this.failuresState.asReadonly();
  readonly reading = this.readingState.asReadonly();
  readonly starting = this.startingState.asReadonly();
  readonly errorKey = this.errorKeyState.asReadonly();
  readonly noticeKey = this.noticeKeyState.asReadonly();
  readonly running = computed(() => !this.statusUnknown() && this.status()?.running === true);
  readonly phase = computed<RunPhase>(() => {
    if (this.statusUnknown()) return 'unknown';
    const status = this.status();
    if (status === null || this.awaitingStart()) return 'checking';
    return status.running ? 'running' : 'idle';
  });
  readonly passResult = computed<PassResult>(() =>
    this.phase() === 'idle' ? passResultFor(this.startMarkerMs(), this.status()?.lastPass ?? null) : 'none',
  );
  readonly startDisabled = computed(() => this.starting() || this.awaitingStart() || this.phase() === 'checking' || this.running());

  constructor() {
    this.reads
      .pipe(
        switchMap(() => this.readStatus()),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((answer) => this.accept(answer));
    this.destroyRef.onDestroy(() => this.pendingWait.unsubscribe());
  }

  load(): void {
    this.reloadAccounts();
    this.refresh();
  }

  reloadAccounts(): void {
    this.accounts.load();
  }

  refresh(): void {
    this.pendingWait.unsubscribe();
    this.readingState.set(true);
    this.reads.next();
  }

  start(): void {
    if (this.startDisabled()) return;
    this.startingState.set(true);
    this.errorKeyState.set(null);
    this.noticeKeyState.set(null);
    const sentAtMs = this.clock();
    this.pipelineApi
      .start()
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.startingState.set(false)),
      )
      .subscribe({
        next: () => {
          this.startMarkerMs.set(sentAtMs);
          this.awaitingStart.set(true);
          this.refresh();
        },
        error: (error: unknown) => this.onStartFailed(statusOf(error)),
      });
  }

  private onStartFailed(status: number): void {
    if (status === HttpStatus.CONFLICT) {
      this.startMarkerMs.set(null);
      this.noticeKeyState.set(ALREADY_RUNNING_NOTICE_KEY);
      this.refresh();
      return;
    }
    if (status === HttpStatus.UNAUTHORIZED) return;
    this.errorKeyState.set(errorKeyFor(status, {}));
  }

  private readStatus(): Observable<StatusAnswer> {
    return this.pipelineApi.status().pipe(
      map((status): StatusAnswer => ({ ok: true, status })),
      catchError((error: unknown) => of<StatusAnswer>({ ok: false, httpStatus: statusOf(error) })),
    );
  }

  private accept(answer: StatusAnswer): void {
    this.readingState.set(false);
    if (answer.ok) {
      this.acceptStatus(answer.status);
      return;
    }
    if (answer.httpStatus === HttpStatus.UNAUTHORIZED) {
      this.awaitingStart.set(false);
      return;
    }
    const failures = this.failures() + 1;
    this.failuresState.set(failures);
    const watching = this.status() === null || this.status()?.running === true || this.awaitingStart();
    if (failures >= RUN_STATUS_MAX_CONSECUTIVE_FAILURES || !watching) {
      this.statusUnknownState.set(true);
      this.awaitingStart.set(false);
      return;
    }
    this.scheduleRead();
  }

  private acceptStatus(status: PipelineStatus): void {
    const wasWatching = this.status()?.running === true || this.awaitingStart();
    this.failuresState.set(0);
    this.statusUnknownState.set(false);
    this.awaitingStart.set(false);
    this.statusState.set(status);
    if (status.running) {
      this.scheduleRead();
      return;
    }
    this.noticeKeyState.set(null);
    if (wasWatching) this.reloadAccounts();
  }

  private scheduleRead(): void {
    this.pendingWait.unsubscribe();
    this.pendingWait = this.wait(RUN_STATUS_POLL_INTERVAL_MS).subscribe(() => this.reads.next());
  }
}
