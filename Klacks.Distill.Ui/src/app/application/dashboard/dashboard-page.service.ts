// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * State of the dashboard ("Übersicht"): every tile loads on its own through a LoadedResource of its own, so a failing read
 * gives an error key in that tile only: the newest open notes and the open notes with a deadline (both from loadNoteCounts,
 * the one place that counts notes; done notes are left out, the notes behind the tile links are the same open tab), the newest
 * notes of every state for the 14-day chart (also from loadNoteCounts: the chart counts the notes Distill wrote, done or not),
 * the accounts, the queue (totals of the waiting bulk mail and of the given-up messages) and the
 * general settings with today's token use; the readiness of the default model is read once. The pipeline status is read on
 * open and then every 30 seconds while the page lives (every 5 seconds while a pass runs, so the tile shows its end soon); when a pass has finished since the last read (another finishedUtc),
 * the other tiles are read again once. runNow starts a pass in the background and then reads the status at once (a 409, a
 * pass already runs, is no error). A 401 ends the polling (the sign-in page takes over). The "seen until" mark comes
 * from the browser (the last 24 hours without one) and moves only through markSeen, never by opening or reloading the page.
 * Provided by the page component, so data, polling and open reads end with the page. Read-only signals only.
 * @param seenMark - Since when notes count as new, and whether that is a remembered mark or the 24-hour fallback
 * @param now - The time of the last status answer (ms since 1970), for the short times and the deadline day
 * @param newSummary - Count, important count and top notes of the new notes; null before the first answer
 * @param deadlineCounts - Overdue and due-today counts; null before the first answer
 * @param status - The pipeline status of the last good read; null before it
 * @param statusErrorKey - i18n key of the error of the last status read; null when it worked or the session ended
 * @param nextPass - When the next automatic pass is about due (ms since 1970); null when unknown or off
 * @param newNotes - The new notes among the newest page (one rule of "new" for the counts below); null before the answer
 * @param importance - The new notes split into high, middle and low importance; null before the answer
 * @param newPerAccount - The number of new notes per account id; empty before the answer
 * @param writtenNotes - The newest notes of every state (done ones included), only for the 14-day chart
 * @param dailyCounts - The notes written per local day of the last 14 days, done or not, null for a day the page says nothing
 * about
 * @param starting - True while the request "read now" (runNow) is open
 * @param runErrorKey - i18n key of the error of the last runNow; null when it worked, a pass already ran or the session ended
 */
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { finalize, forkJoin, map, Subject, Subscription, switchMap } from 'rxjs';
import { DASHBOARD_COUNT_PAGE_SIZE } from '../../domain/constants/dashboard.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { FIRST_PAGE } from '../../domain/constants/paging.constants';
import { DASHBOARD_RUNNING_STATUS_POLL_INTERVAL_MS, DASHBOARD_STATUS_POLL_INTERVAL_MS } from '../../domain/constants/polling.constants';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { countNotesPerDay } from '../../domain/helpers/daily-note-counts.helper';
import { countDeadlines } from '../../domain/helpers/deadline-counts.helper';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { distributeByImportance } from '../../domain/helpers/importance-distribution.helper';
import { newNotesOf, summarizeNewNotes } from '../../domain/helpers/new-notes.helper';
import { nextPassMs } from '../../domain/helpers/next-pass.helper';
import { countNotesPerAccount } from '../../domain/helpers/notes-per-account.helper';
import { seenMarkOf, toSeenUntilTimestamp } from '../../domain/helpers/seen-mark.helper';
import { QueueCounts } from '../../domain/models/dashboard/queue-counts.interface';
import { SeenMark } from '../../domain/models/dashboard/seen-mark.interface';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { PipelineStatus } from '../../domain/models/pipeline/pipeline-status.interface';
import { DistillSettings } from '../../domain/models/settings/distill-settings.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { DataMessagesService } from '../../infrastructure/api/data-messages.service';
import { DataNotesService } from '../../infrastructure/api/data-notes.service';
import { DataPipelineService } from '../../infrastructure/api/data-pipeline.service';
import { DataSettingsService } from '../../infrastructure/api/data-settings.service';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { NoteWritingReadinessService } from '../ai-settings/note-writing-readiness.service';
import { CLOCK } from '../polling/clock.token';
import { WAIT } from '../polling/wait.token';
import { statusOf } from '../shared/http-status.helper';
import { errorKeyOfLoad, toLoadAnswer } from '../shared/load-answer.helper';
import { LoadAnswer } from '../shared/load-answer.type';
import { LoadedResource } from '../shared/loaded-resource';
import { DEADLINE_NOTES_FILTER, NEWEST_NOTES_FILTER, WAITING_COUNT_QUERY, WRITTEN_NOTES_FILTER } from './dashboard-queries.constants';

@Injectable()
export class DashboardPageService {
  private readonly notesApi = inject(DataNotesService);
  private readonly accountsApi = inject(DataSourceAccountsService);
  private readonly messagesApi = inject(DataMessagesService);
  private readonly settingsApi = inject(DataSettingsService);
  private readonly pipelineApi = inject(DataPipelineService);
  private readonly storage = inject(PreferenceStorageService);
  private readonly readiness = inject(NoteWritingReadinessService);
  private readonly wait = inject(WAIT);
  private readonly clock = inject(CLOCK);
  private readonly destroyRef = inject(DestroyRef);

  private readonly statusReads = new Subject<void>();
  private pendingWait: Subscription = Subscription.EMPTY;
  private statusSeen = false;
  private lastFinishedUtc: string | null = null;

  private readonly mark = signal<SeenMark>(seenMarkOf(this.storage.read(StorageKeys.NOTES_SEEN_UNTIL), this.clock()));
  private readonly nowState = signal(this.clock());
  private readonly statusState = signal<PipelineStatus | null>(null);
  private readonly statusError = signal<string | null>(null);
  private readonly startingState = signal(false);
  private readonly runError = signal<string | null>(null);

  readonly seenMark = this.mark.asReadonly();
  readonly now = this.nowState.asReadonly();
  readonly status = this.statusState.asReadonly();
  readonly statusErrorKey = this.statusError.asReadonly();
  readonly starting = this.startingState.asReadonly();
  readonly runErrorKey = this.runError.asReadonly();

  readonly newestNotes = new LoadedResource<PagedList<NoteListItem> | null>(
    () => this.notesApi.list(NEWEST_NOTES_FILTER),
    null,
    this.destroyRef,
  );
  readonly writtenNotes = new LoadedResource<PagedList<NoteListItem> | null>(
    () => this.notesApi.list(WRITTEN_NOTES_FILTER),
    null,
    this.destroyRef,
  );
  readonly deadlineNotes = new LoadedResource<PagedList<NoteListItem> | null>(
    () => this.notesApi.list(DEADLINE_NOTES_FILTER),
    null,
    this.destroyRef,
  );
  readonly accounts = new LoadedResource<readonly SourceAccountSummary[]>(() => this.accountsApi.list(), [], this.destroyRef);
  readonly queue = new LoadedResource<QueueCounts | null>(
    () =>
      forkJoin({
        waiting: this.messagesApi.bulk(WAITING_COUNT_QUERY).pipe(map((page) => page.totalCount)),
        failed: this.messagesApi.failed(FIRST_PAGE, DASHBOARD_COUNT_PAGE_SIZE).pipe(map((page) => page.totalCount)),
      }),
    null,
    this.destroyRef,
  );
  readonly settings = new LoadedResource<DistillSettings | null>(() => this.settingsApi.get(), null, this.destroyRef);

  readonly newSummary = computed(() => {
    const page = this.newestNotes.value();
    const fresh = this.newNotes();
    return page === null || fresh === null ? null : summarizeNewNotes(page, fresh);
  });
  readonly newNotes = computed(() => {
    const page = this.newestNotes.value();
    return page === null ? null : newNotesOf(page, this.mark().sinceMs);
  });
  readonly importance = computed(() => {
    const notes = this.newNotes();
    return notes === null ? null : distributeByImportance(notes);
  });
  readonly newPerAccount = computed(() => countNotesPerAccount(this.newNotes() ?? []));
  readonly dailyCounts = computed(() => {
    const page = this.writtenNotes.value();
    return page === null ? null : countNotesPerDay(page, this.now());
  });
  readonly deadlineCounts = computed(() => {
    const page = this.deadlineNotes.value();
    return page === null ? null : countDeadlines(page, this.now());
  });
  readonly nextPass = computed(() => {
    const status = this.status();
    return status === null ? null : nextPassMs(status);
  });

  constructor() {
    this.statusReads
      .pipe(
        switchMap(() => toLoadAnswer(this.pipelineApi.status())),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((answer) => this.acceptStatus(answer));
    this.destroyRef.onDestroy(() => this.pendingWait.unsubscribe());
  }

  load(): void {
    this.loadTiles();
    this.readiness.check();
    this.reloadStatus();
  }

  loadNoteCounts(): void {
    this.newestNotes.load();
    this.writtenNotes.load();
    this.deadlineNotes.load();
  }

  reloadStatus(): void {
    this.pendingWait.unsubscribe();
    this.statusReads.next();
  }

  runNow(): void {
    if (this.startingState() || this.statusState()?.running) return;
    this.startingState.set(true);
    this.runError.set(null);
    this.pipelineApi
      .start()
      .pipe(
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.startingState.set(false)),
      )
      .subscribe({
        next: () => this.reloadStatus(),
        error: (error: unknown) => this.onStartFailed(statusOf(error)),
      });
  }

  markSeen(): void {
    const nowMs = this.clock();
    this.storage.write(StorageKeys.NOTES_SEEN_UNTIL, toSeenUntilTimestamp(nowMs));
    this.mark.set({ sinceMs: nowMs, remembered: true });
  }

  private onStartFailed(status: number): void {
    if (status === HttpStatus.CONFLICT) {
      this.reloadStatus();
      return;
    }
    if (status === HttpStatus.UNAUTHORIZED) return;
    this.runError.set(errorKeyFor(status, {}));
  }

  private loadTiles(): void {
    this.loadNoteCounts();
    this.accounts.load();
    this.queue.load();
    this.settings.load();
  }

  private acceptStatus(answer: LoadAnswer<PipelineStatus>): void {
    this.nowState.set(this.clock());
    this.statusError.set(errorKeyOfLoad(answer));
    if (!answer.ok && answer.status === HttpStatus.UNAUTHORIZED) return;
    if (answer.ok) {
      this.followPasses(answer.value);
      this.statusState.set(answer.value);
    }
    const running = this.statusState()?.running === true;
    const interval = running ? DASHBOARD_RUNNING_STATUS_POLL_INTERVAL_MS : DASHBOARD_STATUS_POLL_INTERVAL_MS;
    this.pendingWait = this.wait(interval).subscribe(() => this.reloadStatus());
  }

  private followPasses(status: PipelineStatus): void {
    const finishedUtc = status.lastPass?.finishedUtc ?? null;
    const passFinished = this.statusSeen && finishedUtc !== this.lastFinishedUtc;
    this.statusSeen = true;
    this.lastFinishedUtc = finishedUtc;
    if (passFinished) this.loadTiles();
  }
}
