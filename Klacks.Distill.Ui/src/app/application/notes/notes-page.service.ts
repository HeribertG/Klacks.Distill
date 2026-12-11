// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * State of the notes page: the filter with its state tab, the current page of notes, the counts of the tabs, the accounts for the
 * account filter, loading, the error text key, and the owner's actions on notes.
 *
 * Loading:
 * - The notes load through the shared PagedListLoader, the counts through their own latest-wins request; a newer request replaces
 *   an older one.
 * - The filter comes from the address (see noteFilterFromQuery). The first selection always asks; a later one asks again on page 1
 *   only when it differs.
 * - "Received more than N days ago" becomes the instant now − N days once per selection, so the list, the counts and "mark all
 *   shown done" use the same instant.
 * - Totals are approximate: the list's total and its page, and the counts, are separate reads.
 * - When a page after the first comes back empty although the list still has notes (the last ones of that page were marked
 *   or reopened), the service asks once more for the last page that exists and shows that one.
 * - showPageOf reads the list again under the same filter, asking the API for the page that holds one note (query "focus"),
 *   and takes the page of the answer as the current page; a note that is not in the list leaves the current page as it is.
 *
 * Actions:
 * - An action hides its card when it is subscribed and it certainly moves the note out of the list (leavesStateTab, with the
 *   state the list asks for: the tab, or SteppedBack while the filter "read, moved or deleted" applies). The undo of a "done" (undo true)
 *   restores the exact earlier state, so it never hides the card and shows it again.
 * - A failure shows the card again. A 404 keeps it hidden (the note is gone).
 * - Every answer, also a failure, reloads the list (the current page) and the counts: the 204 carries no state.
 * - Hidden cards are forgotten on a new selection or a page change.
 *
 * Check on return: a note the NoteRecheckService answered replaces its card in place (same position, so the focus stays), but only
 *   for the page it was answered on; any newer page from the API wins. When its state changed the counts are read again, the list
 *   is not; an unchanged answer changes nothing.
 *
 * "Mark all shown done":
 * - bulkTarget holds the tab, its count, the list time and the tab's digest of the same latest counts answer, never an adjusted
 *   count and never the digest of the other tab; it is null while the counts or the list load, while a single action or a bulk
 *   is pending, in the Done and All tabs and at a count of 0 (the bulk is offered on Open only).
 * - After every answer the list and the counts are read again. On 409 the fresh counts decide: when count and digest are both
 *   unchanged (a concurrent write only), the bulk is sent once more with the fresh values; otherwise it comes back as "changed"
 *   with the fresh target for the owner to confirm. A 400 with the key ListedAtUtc or Digest reloads the counts and comes back
 *   as "changed" without a second try. There is no undo of a bulk.
 *
 * Read-only signals only.
 * @param filter - Filter, state tab, search text, sort and page of the list
 * @param result - The page the API returned last; null before the first answer
 * @param items - The notes of that page without the hidden ones
 * @param counts - The counts of the tabs under the filter with their list time (done holds the stepped-back notes); null before the first answer or after a failure
 * @param countsLoading - True while a counts request is open
 * @param accounts - The accounts offered by the account filter
 * @param loading - True while a list request is open
 * @param errorKey - i18n key of the error text of the last list request; null when it worked
 * @param busy - Ids of the notes with an action in flight
 * @param bulkPending - True while "mark all shown done" runs
 * @param bulkTarget - Tab, count, list time and digest for "mark all shown done"; null when it cannot be offered now. The
 *   bulk is sent with the filter the target was computed for (the caller passes it), and a fresh target after a 409 is taken
 *   for the target's own tab and only while the selection is still that filter
 * @param shownCount - The count of bulkTarget; null when there is none
 * @param noNotesAtAll - True when the counts say there is no note in any state under the filter
 */
import { HttpErrorResponse } from '@angular/common/http';
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, defer, finalize, map, Observable, of, Subject, switchMap, take, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { DEFAULT_NOTE_SORT } from '../../domain/constants/note-filter.constants';
import { BULK_DONE_STATE, DEFAULT_NOTE_STATE, DIGEST_ERROR_KEY, LISTED_AT_UTC_ERROR_KEY } from '../../domain/constants/note-state.constants';
import { DEFAULT_PAGE_SIZE, FIRST_PAGE } from '../../domain/constants/paging.constants';
import { noteStateQuery, sameNoteFilter } from '../../domain/helpers/note-filter-query.helper';
import { lastPageOf } from '../../domain/helpers/last-page.helper';
import { leavesStateTab } from '../../domain/helpers/note-state-action.helper';
import { hasProblemDetailsKey } from '../../domain/helpers/problem-details-key.helper';
import { receivedBeforeUtc } from '../../domain/helpers/received-before.helper';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { BulkDoneTarget } from '../../domain/models/notes/bulk-done-target.interface';
import { NoteAction } from '../../domain/models/notes/note-action.type';
import { NoteFilterSelection } from '../../domain/models/notes/note-filter-selection.type';
import { NoteListFilter } from '../../domain/models/notes/note-list-filter.interface';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../domain/models/notes/note-state-counts.interface';
import { NoteStateTab } from '../../domain/models/notes/note-state-tab.type';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { DataNotesService } from '../../infrastructure/api/data-notes.service';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { CLOCK } from '../polling/clock.token';
import { statusOf } from '../shared/http-status.helper';
import { toLoadAnswer } from '../shared/load-answer.helper';
import { LoadAnswer } from '../shared/load-answer.type';
import { PagedListLoader } from '../shared/paged-list-loader';
import { MarkShownDoneResult } from './mark-shown-done-result.type';
import { NoteActionResult } from './note-action-result.type';
import { NoteRecheckService } from './note-recheck.service';
import { RecheckedNotes } from './rechecked-notes.interface';

export const DEFAULT_NOTE_FILTER: NoteListFilter = {
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
  olderThanDays: null,
  receivedBefore: null,
  state: DEFAULT_NOTE_STATE,
  readOrMoved: false,
  sort: DEFAULT_NOTE_SORT,
  page: FIRST_PAGE,
  pageSize: DEFAULT_PAGE_SIZE,
};

const withId = (ids: ReadonlySet<string>, id: string, included: boolean): ReadonlySet<string> => {
  const next = new Set(ids);
  if (included) next.add(id);
  else next.delete(id);
  return next;
};

const targetOf = (counts: NoteStateCounts, state: NoteStateTab): BulkDoneTarget | null =>
  state === BULK_DONE_STATE && counts.open > 0
    ? { state: BULK_DONE_STATE, count: counts.open, listedAtUtc: counts.listedAtUtc, digest: counts.openDigest }
    : null;

const sameState = (left: NoteListItem, right: NoteListItem): boolean =>
  left.state === right.state && left.stateReason === right.stateReason && left.sourceReadState === right.sourceReadState;

const sameSelection = (left: NoteListFilter, right: NoteListFilter): boolean =>
  sameNoteFilter(left, right) && left.receivedBefore === right.receivedBefore;

@Injectable()
export class NotesPageService {
  private readonly notesApi = inject(DataNotesService);
  private readonly accountsApi = inject(DataSourceAccountsService);
  private readonly clock = inject(CLOCK);
  private readonly recheck = inject(NoteRecheckService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly notes = new PagedListLoader<NoteListFilter, NoteListItem>((filter) => this.fetchNotes(filter), this.destroyRef);
  private readonly countRequests = new Subject<NoteListFilter>();
  private readonly countAnswers = new Subject<LoadAnswer<NoteStateCounts>>();
  private readonly currentFilter = signal<NoteListFilter>(DEFAULT_NOTE_FILTER);
  private readonly accountList = signal<readonly SourceAccountSummary[]>([]);
  private readonly countValues = signal<NoteStateCounts | null>(null);
  private readonly countsBusy = signal(false);
  private readonly hiddenIds = signal<ReadonlySet<string>>(new Set<string>());
  private readonly busyIds = signal<ReadonlySet<string>>(new Set<string>());
  private readonly bulkBusy = signal(false);
  private readonly rechecked = signal<RecheckedNotes>({ page: null, notes: new Map<string, NoteListItem>() });
  private selected = false;

  readonly filter = this.currentFilter.asReadonly();
  readonly result = this.notes.result;
  readonly accounts = this.accountList.asReadonly();
  readonly loading = this.notes.loading;
  readonly errorKey = this.notes.errorKey;
  readonly counts = this.countValues.asReadonly();
  readonly countsLoading = this.countsBusy.asReadonly();
  readonly busy = this.busyIds.asReadonly();
  readonly bulkPending = this.bulkBusy.asReadonly();
  readonly items = computed(() => {
    const page = this.result();
    const rechecked = this.rechecked();
    const fresh = rechecked.page === page ? rechecked.notes : null;
    return (page?.items ?? [])
      .filter((note) => !this.hiddenIds().has(note.messageRefId))
      .map((note) => fresh?.get(note.messageRefId) ?? note);
  });
  readonly bulkTarget = computed((): BulkDoneTarget | null => {
    const counts = this.countValues();
    if (counts === null || this.countsBusy() || this.loading() || this.busyIds().size > 0 || this.bulkBusy()) return null;
    return targetOf(counts, this.currentFilter().state);
  });
  readonly shownCount = computed((): number | null => this.bulkTarget()?.count ?? null);
  readonly noNotesAtAll = computed(() => {
    const counts = this.countValues();
    return counts !== null && counts.open + counts.done === 0;
  });

  constructor() {
    this.countRequests
      .pipe(
        switchMap((filter) => toLoadAnswer(this.notesApi.counts(filter))),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((answer) => {
        this.countsBusy.set(false);
        this.countValues.set(answer.ok ? answer.value : null);
        this.countAnswers.next(answer);
      });
    this.recheck.rechecked.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((note) => this.replaceInPlace(note));
  }

  loadAccounts(): void {
    this.accountsApi.list().subscribe({
      next: (accounts) => this.accountList.set(accounts),
      error: () => this.accountList.set([]),
    });
  }

  select(selection: NoteFilterSelection): void {
    if (this.selected && sameNoteFilter(this.currentFilter(), selection)) return;
    this.selected = true;
    const receivedBefore = receivedBeforeUtc(selection.olderThanDays, this.clock());
    this.currentFilter.update((filter) => ({ ...filter, ...selection, receivedBefore, page: FIRST_PAGE }));
    this.hiddenIds.set(new Set<string>());
    this.refresh();
  }

  showPageOf(messageRefId: string): void {
    this.hiddenIds.set(new Set<string>());
    this.notes.load({ ...this.currentFilter(), focus: messageRefId });
  }

  changePage(page: number): void {
    this.currentFilter.update((filter) => ({ ...filter, page }));
    this.hiddenIds.set(new Set<string>());
    this.notes.load(this.currentFilter());
  }

  reload(): void {
    this.refresh();
  }

  act(note: NoteListItem, action: NoteAction, undo = false): Observable<NoteActionResult> {
    const id = note.messageRefId;
    return defer(() => {
      this.hiddenIds.update((ids) => withId(ids, id, !undo && leavesStateTab(noteStateQuery(this.currentFilter()), action)));
      this.busyIds.update((ids) => withId(ids, id, true));
      return this.notesApi.act(id, action, undo);
    }).pipe(
      map((): NoteActionResult => ({ kind: 'changed' })),
      catchError((error: unknown) => of(this.failureOf(statusOf(error)))),
      tap((result) => this.settle(id, result)),
    );
  }

  markShownDone(target: BulkDoneTarget, filter: NoteListFilter): Observable<MarkShownDoneResult> {
    return defer(() => {
      this.bulkBusy.set(true);
      return this.sendBulk(filter, target, true);
    }).pipe(finalize(() => this.bulkBusy.set(false)));
  }

  private sendBulk(filter: NoteListFilter, target: BulkDoneTarget, mayRetry: boolean): Observable<MarkShownDoneResult> {
    return this.notesApi.markShownDone(filter, target).pipe(
      map((answer): MarkShownDoneResult => ({ kind: 'marked', marked: answer.marked })),
      tap(() => this.refresh()),
      catchError((error: unknown) => this.afterBulkRefusal(filter, target, error, mayRetry)),
    );
  }

  private afterBulkRefusal(filter: NoteListFilter, target: BulkDoneTarget, error: unknown, mayRetry: boolean): Observable<MarkShownDoneResult> {
    const status = statusOf(error);
    const conflict = status === HttpStatus.CONFLICT;
    const staleCounts =
      status === HttpStatus.BAD_REQUEST &&
      error instanceof HttpErrorResponse &&
      (hasProblemDetailsKey(error.error, LISTED_AT_UTC_ERROR_KEY) || hasProblemDetailsKey(error.error, DIGEST_ERROR_KEY));
    if (!conflict && !staleCounts) {
      this.refresh();
      return of<MarkShownDoneResult>({ kind: 'failed', status });
    }
    return this.reloadAndAwaitCounts().pipe(
      switchMap((answer) => {
        const fresh = answer.ok && sameSelection(this.currentFilter(), filter) ? targetOf(answer.value, target.state) : null;
        if (conflict && mayRetry && fresh !== null && fresh.count === target.count && fresh.digest === target.digest) {
          return this.sendBulk(filter, fresh, false);
        }
        return of<MarkShownDoneResult>({ kind: 'changed', target: fresh });
      }),
    );
  }

  private fetchNotes(filter: NoteListFilter): Observable<PagedList<NoteListItem>> {
    return this.notesApi.list(filter).pipe(
      switchMap((page) => {
        if (filter.focus !== undefined) this.adoptPage(filter, page.page);
        const last = lastPageOf(page.totalCount, filter.pageSize);
        if (page.items.length > 0 || page.totalCount === 0 || filter.page === FIRST_PAGE || last === filter.page) return of(page);
        const moved: NoteListFilter = { ...filter, focus: undefined, page: last };
        if (filter.focus === undefined) this.currentFilter.update((current) => (current === filter ? moved : current));
        else this.adoptPage(filter, last);
        this.hiddenIds.set(new Set<string>());
        return this.notesApi.list(moved);
      }),
    );
  }

  private adoptPage(asked: NoteListFilter, page: number): void {
    this.currentFilter.update((current) => (current.page === asked.page && sameSelection(current, asked) ? { ...current, page } : current));
  }

  private reloadAndAwaitCounts():Observable<LoadAnswer<NoteStateCounts>> {
    return new Observable<LoadAnswer<NoteStateCounts>>((subscriber) => {
      const subscription = this.countAnswers.pipe(take(1)).subscribe(subscriber);
      this.refresh();
      return subscription;
    });
  }

  private failureOf(status: number): NoteActionResult {
    return status === HttpStatus.NOT_FOUND ? { kind: 'gone' } : { kind: 'failed', status };
  }

  private settle(id: string, result: NoteActionResult): void {
    this.busyIds.update((ids) => withId(ids, id, false));
    if (result.kind === 'failed') this.hiddenIds.update((ids) => withId(ids, id, false));
    if (result.kind === 'gone') this.hiddenIds.update((ids) => withId(ids, id, true));
    this.refresh();
  }

  private replaceInPlace(note: NoteListItem): void {
    const page = this.result();
    const current = this.rechecked();
    const shown = page?.items.find((item) => item.messageRefId === note.messageRefId);
    if (page === null || shown === undefined) return;
    const before = (current.page === page ? current.notes.get(note.messageRefId) : undefined) ?? shown;
    if (sameState(before, note)) return;
    const notes = new Map(current.page === page ? current.notes : []);
    notes.set(note.messageRefId, note);
    this.rechecked.set({ page, notes });
    this.countsBusy.set(true);
    this.countRequests.next(this.currentFilter());
  }

  private refresh(): void {
    this.notes.load(this.currentFilter());
    this.countsBusy.set(true);
    this.countRequests.next(this.currentFilter());
  }
}
