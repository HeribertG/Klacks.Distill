// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { BulkDoneTarget } from '../../domain/models/notes/bulk-done-target.interface';
import { NoteFilterSelection } from '../../domain/models/notes/note-filter-selection.type';
import { NoteListItem } from '../../domain/models/notes/note-list-item.interface';
import { NoteStateCounts } from '../../domain/models/notes/note-state-counts.interface';
import { PagedList } from '../../domain/models/shared/paged-list.interface';
import { CLOCK } from '../polling/clock.token';
import { MarkShownDoneResult } from './mark-shown-done-result.type';
import { NoteActionResult } from './note-action-result.type';
import { NotesPageService } from './notes-page.service';

const NOW_MS = Date.UTC(2026, 10, 28, 12, 0, 0);
const LISTED = '2026-11-28T11:59:59.123Z';
const LISTED_LATER = '2026-11-28T12:00:05.456Z';
const OPEN_DIGEST = '9e107d9d372bb6826bd81d3542a419d6';
const OTHER_OPEN_DIGEST = 'e4d909c290d0fb1ca068ffaddf22cbd0';
const STEPPED_BACK_DIGEST = '0cc175b9c0f1b6a831c399e269772661';
const EMPTY_DIGEST = 'd41d8cd98f00b204e9800998ecf8427e';
const COUNTS: NoteStateCounts = { open: 2, steppedBack: 1, done: 5, listedAtUtc: LISTED, openDigest: OPEN_DIGEST, steppedBackDigest: STEPPED_BACK_DIGEST };
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const CONFLICT = { status: 409, statusText: 'Conflict' };

const note = (topic: string): NoteListItem => ({
  messageRefId: `ref-${topic}`,
  sourceAccountId: 'a-1',
  sourceAccountName: 'Privat',
  platform: 'Mail',
  senderName: 'Anna',
  senderAddress: 'anna@example.org',
  subject: 'Betreff',
  receivedUtc: '2026-11-26T08:30:00Z',
  topic,
  gist: 'Kurz gesagt',
  expectedAction: null,
  deadline: null,
  importance: 3,
  kind: 'Request',
  reason: 'Weil',
  gistKind: 'Summary',
  chatContext: null,
  withoutAi: false,
  openUrl: null,
  state: 'Open',
  stateReason: null,
  doneUtc: null,
  keptOpenUtc: null,
  sourceReadState: 'Unknown',
  sourceReadUtc: null,
  notice: 'None',
});

const pageOf = (items: readonly NoteListItem[]): PagedList<NoteListItem> => ({ items, totalCount: items.length, page: 1, pageSize: 50 });

const selection = (change: Partial<NoteFilterSelection> = {}): NoteFilterSelection => ({
  minImportance: null,
  kind: null,
  accountId: null,
  hasDeadline: null,
  olderThanDays: null,
  sort: 'Importance',
  search: '',
  state: 'Open',
  readOrMoved: false,
  ...change,
});

describe('NotesPageService: note state', () => {
  let service: NotesPageService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [NotesPageService, provideHttpClient(), provideHttpClientTesting(), { provide: CLOCK, useValue: () => NOW_MS }],
    });
    service = TestBed.inject(NotesPageService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => {
    try {
      http.verify();
    } finally {
      TestBed.resetTestingModule();
    }
  });

  const only = (url: string): TestRequest => {
    const requests = http.match((candidate) => candidate.url === url);
    expect(requests.length).toBe(1);
    return requests[0];
  };
  const none = (url: string): void => {
    expect(http.match((candidate) => candidate.url === url)).toEqual([]);
  };
  const answerReload = (items: readonly NoteListItem[], counts: NoteStateCounts = COUNTS): void => {
    only('/api/notes').flush(pageOf(items));
    only('/api/notes/counts').flush(counts);
  };
  const start = (change: Partial<NoteFilterSelection> = {}, items = [note('a'), note('b')]): void => {
    service.select(selection(change));
    answerReload(items);
  };
  const topics = (): string[] => service.items().map((item) => item.topic);
  const openTarget = (): BulkDoneTarget => ({ state: 'Open', count: COUNTS.open, listedAtUtc: LISTED, digest: OPEN_DIGEST });

  it('asks for the counts together with the list, with the filters but without tab, order and page', () => {
    service.select(selection({ minImportance: 4, state: 'Done', sort: 'Received' }));

    const list = only('/api/notes');
    const counts = only('/api/notes/counts');
    expect(counts.request.params.keys()).toEqual(['minImportance']);
    expect(list.request.params.get('state')).toBe('Done');
    list.flush(pageOf([]));
    counts.flush(COUNTS);
    expect(service.counts()).toEqual(COUNTS);
  });

  it('turns "older than 7 days" into one instant with Z from the clock and sends it to the list and the counts', () => {
    service.select(selection({ olderThanDays: 7 }));

    const list = only('/api/notes');
    const counts = only('/api/notes/counts');
    expect(list.request.params.get('receivedBefore')).toBe('2026-11-21T12:00:00.000Z');
    expect(counts.request.params.get('receivedBefore')).toBe('2026-11-21T12:00:00.000Z');
    list.flush(pageOf([]));
    counts.flush(COUNTS);
  });

  it('offers the count and the list time of one counts answer as a pair in the open tab only, none in the done and all tabs, also with "read or moved"', () => {
    start();
    expect(service.bulkTarget()).toEqual({ state: 'Open', count: COUNTS.open, listedAtUtc: LISTED, digest: OPEN_DIGEST });
    expect(service.shownCount()).toBe(COUNTS.open);

    service.select(selection({ state: 'Done', readOrMoved: true }));
    answerReload([]);
    expect(service.bulkTarget()).toBeNull();

    service.select(selection({ state: 'Done' }));
    answerReload([]);
    expect(service.bulkTarget()).toBeNull();

    service.select(selection({ state: 'All' }));
    answerReload([]);
    expect(service.bulkTarget()).toBeNull();
  });

  it('offers nothing to mark at a count of 0', () => {
    start({}, []);
    service.reload();
    answerReload([], { ...COUNTS, open: 0 });

    expect(service.bulkTarget()).toBeNull();
  });

  it('offers nothing to mark while the list or the counts load or a single action is pending', () => {
    service.select(selection());
    only('/api/notes/counts').flush(COUNTS);
    expect(service.bulkTarget()).toBeNull();
    only('/api/notes').flush(pageOf([note('a'), note('b')]));
    expect(service.bulkTarget()).not.toBeNull();

    service.act(note('a'), 'done').subscribe();
    expect(service.bulkTarget()).toBeNull();
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    expect(service.bulkTarget()).toBeNull();
    answerReload([note('b')], { ...COUNTS, open: 1 });

    expect(service.bulkTarget()).toEqual({ state: 'Open', count: 1, listedAtUtc: LISTED, digest: OPEN_DIGEST });
  });

  it('knows that there are no notes at all only when every count is 0', () => {
    start();
    expect(service.noNotesAtAll()).toBe(false);

    service.reload();
    answerReload([], { open: 0, steppedBack: 0, done: 0, listedAtUtc: LISTED, openDigest: EMPTY_DIGEST, steppedBackDigest: EMPTY_DIGEST });
    expect(service.noNotesAtAll()).toBe(true);
  });

  it('asks for the state SteppedBack while "read or moved" is chosen under Done or All, and for the tab under Open', () => {
    const askedState = (change: Partial<NoteFilterSelection>): string | null => {
      service.select(selection(change));
      const list = only('/api/notes');
      const state = list.request.params.get('state');
      list.flush(pageOf([]));
      only('/api/notes/counts').flush(COUNTS);
      return state;
    };

    expect(askedState({ state: 'Done', readOrMoved: true })).toBe('SteppedBack');
    expect(askedState({ state: 'All', readOrMoved: true })).toBe('SteppedBack');
    expect(askedState({ state: 'Open', readOrMoved: true })).toBe('Open');
    expect(askedState({ state: 'Done', readOrMoved: false })).toBe('Done');
  });

  it('hides a note marked done or kept open under "read or moved", and one reopened under Done', () => {
    start({ state: 'Done', readOrMoved: true }, [{ ...note('a'), state: 'SteppedBack', stateReason: 'ReadInSource' }, { ...note('b'), state: 'SteppedBack', stateReason: 'GoneFromInbox' }]);
    service.act(service.items()[0], 'done').subscribe();
    expect(topics()).toEqual(['b']);
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    answerReload([{ ...note('b'), state: 'SteppedBack', stateReason: 'GoneFromInbox' }]);

    service.act(service.items()[0], 'keep-open').subscribe();
    expect(topics()).toEqual([]);
    only('/api/notes/ref-b/kept-open').flush(null, NO_CONTENT);
    answerReload([]);

    service.select(selection({ state: 'Done' }));
    answerReload([{ ...note('c'), state: 'Done', stateReason: 'DoneByYou' }]);
    service.act(service.items()[0], 'reopen').subscribe();
    expect(topics()).toEqual([]);
    only('/api/notes/ref-c/done').flush(null, NO_CONTENT);
    answerReload([]);
  });

  it('hides a note when done moves it out of the open tab, keeps it hidden after the answer and reloads list and counts', () => {
    start();
    const results: NoteActionResult[] = [];

    service.act(note('a'), 'done').subscribe((result) => results.push(result));

    expect(topics()).toEqual(['b']);
    expect(service.busy().has('ref-a')).toBe(true);
    const write = only('/api/notes/ref-a/done');
    expect(write.request.method).toBe('PUT');
    write.flush(null, NO_CONTENT);
    expect(results).toEqual([{ kind: 'changed' }]);
    expect(service.busy().has('ref-a')).toBe(false);
    answerReload([note('a'), note('b')]);
    expect(topics()).toEqual(['b']);
  });

  it('hides nothing before the action is subscribed', () => {
    start();

    const action = service.act(note('a'), 'done');

    expect(topics()).toEqual(['a', 'b']);
    none('/api/notes/ref-a/done');
    action.subscribe();
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    answerReload([note('b')]);
  });

  it('reloads the current page, not the first, after a write', () => {
    start();
    service.changePage(3);
    only('/api/notes').flush({ ...pageOf([note('c')]), page: 3 });

    service.act(note('c'), 'done').subscribe();
    only('/api/notes/ref-c/done').flush(null, NO_CONTENT);

    const list = only('/api/notes');
    expect(list.request.params.get('page')).toBe('3');
    list.flush({ ...pageOf([]), page: 3 });
    only('/api/notes/counts').flush(COUNTS);
  });

  it('goes once to the last page when the shown page has become empty after a write, so no page after the last stays blank', () => {
    start();
    service.changePage(3);
    only('/api/notes').flush({ items: [note('c')], totalCount: 101, page: 3, pageSize: 50 });

    service.act(note('c'), 'done').subscribe();
    only('/api/notes/ref-c/done').flush(null, NO_CONTENT);
    const emptied = only('/api/notes');
    expect(emptied.request.params.get('page')).toBe('3');
    emptied.flush({ items: [], totalCount: 100, page: 3, pageSize: 50 });

    const last = only('/api/notes');
    expect(last.request.params.get('page')).toBe('2');
    expect(service.filter().page).toBe(2);
    last.flush({ items: [], totalCount: 100, page: 2, pageSize: 50 });
    only('/api/notes/counts').flush(COUNTS);

    none('/api/notes');
    expect(service.result()?.page).toBe(2);
  });

  it('stays on the first page when it is empty', () => {
    start({}, []);
    service.reload();
    only('/api/notes').flush({ items: [], totalCount: 3, page: 1, pageSize: 50 });
    only('/api/notes/counts').flush(COUNTS);

    none('/api/notes');
    expect(service.filter().page).toBe(1);
  });

  it('puts the note back when the write fails and reloads list and counts, because the write may have reached the server', () => {
    start();
    const results: NoteActionResult[] = [];

    service.act(note('a'), 'done').subscribe((result) => results.push(result));
    only('/api/notes/ref-a/done').flush(null, { status: 500, statusText: 'Server Error' });

    expect(results).toEqual([{ kind: 'failed', status: 500 }]);
    expect(topics()).toEqual(['a', 'b']);
    expect(service.busy().size).toBe(0);
    answerReload([note('a'), note('b')]);
    expect(topics()).toEqual(['a', 'b']);
  });

  it('keeps a note hidden, says it is gone and reloads on 404', () => {
    start();
    const results: NoteActionResult[] = [];

    service.act(note('a'), 'done').subscribe((result) => results.push(result));
    only('/api/notes/ref-a/done').flush(null, { status: 404, statusText: 'Not Found' });

    expect(results).toEqual([{ kind: 'gone' }]);
    answerReload([note('a'), note('b')]);
    expect(topics()).toEqual(['b']);
  });

  it('does not hide a note marked done in the all tab and shows its new state after the reload', () => {
    start({ state: 'All' });

    service.act(note('a'), 'done').subscribe();
    expect(topics()).toEqual(['a', 'b']);
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    answerReload([{ ...note('a'), state: 'Done', stateReason: 'DoneByYou' }, note('b')]);

    expect(service.items()[0].state).toBe('Done');
  });

  it('never hides a note on the undo of a done, also in the done tab, because the undo restores the earlier state', () => {
    start({ state: 'Done' }, [{ ...note('a'), state: 'SteppedBack', stateReason: 'ReadInSource' }]);
    service.act(service.items()[0], 'done').subscribe();
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    answerReload([{ ...note('a'), state: 'Done', stateReason: 'DoneByYou' }]);

    service.act(service.items()[0], 'reopen', true).subscribe();
    expect(topics()).toEqual(['a']);
    const undo = only('/api/notes/ref-a/done');
    expect(undo.request.params.get('undo')).toBe('true');
    undo.flush(null, NO_CONTENT);
    answerReload([{ ...note('a'), state: 'SteppedBack', stateReason: 'ReadInSource' }]);

    expect(service.items()[0].state).toBe('SteppedBack');
  });

  it('shows a note again after an undo of done', () => {
    start();
    service.act(note('a'), 'done').subscribe();
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    answerReload([note('b')]);

    service.act(note('a'), 'reopen').subscribe();
    const undo = only('/api/notes/ref-a/done');
    expect(undo.request.method).toBe('DELETE');
    undo.flush(null, NO_CONTENT);
    answerReload([note('a'), note('b')]);

    expect(topics()).toEqual(['a', 'b']);
  });

  it('forgets hidden notes on a new selection', () => {
    start();
    service.act(note('a'), 'done').subscribe();
    only('/api/notes/ref-a/done').flush(null, NO_CONTENT);
    answerReload([note('b')]);

    service.select(selection({ state: 'All' }));
    answerReload([{ ...note('a'), state: 'Done', stateReason: 'DoneByYou' }, note('b')]);

    expect(topics()).toEqual(['a', 'b']);
  });

  it('marks all shown done with the filter of the list, the tab, the count and the list time unchanged, and reloads after it', () => {
    start({ olderThanDays: 7, kind: 'Request' });
    const results: MarkShownDoneResult[] = [];

    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));

    const bulk = only('/api/notes/done');
    expect(bulk.request.method).toBe('POST');
    expect(bulk.request.body).toEqual({
      filter: { minImportance: null, kind: 'Request', accountId: null, hasDeadline: null, search: null, receivedBefore: '2026-11-21T12:00:00.000Z', state: 'Open' },
      count: COUNTS.open,
      listedAtUtc: LISTED,
      digest: OPEN_DIGEST,
    });
    bulk.flush({ marked: COUNTS.open });
    expect(results).toEqual([{ kind: 'marked', marked: COUNTS.open }]);
    answerReload([], { ...COUNTS, open: 0, done: 7, listedAtUtc: LISTED_LATER, openDigest: EMPTY_DIGEST });
  });

  it('sends the filter the target was computed for, not a later one', () => {
    start({ kind: 'Request' });
    const computedFor = service.filter();
    service.select(selection({ kind: 'Reply' }));
    answerReload([note('a')]);

    service.markShownDone(openTarget(), computedFor).subscribe();

    const bulk = only('/api/notes/done');
    expect(bulk.request.body.filter.kind).toBe('Request');
    bulk.flush({ marked: COUNTS.open });
    answerReload([], { ...COUNTS, open: 0 });
  });

  it('offers no second bulk while one runs', () => {
    start();

    service.markShownDone(openTarget(), service.filter()).subscribe();

    expect(service.bulkPending()).toBe(true);
    expect(service.bulkTarget()).toBeNull();
    only('/api/notes/done').flush({ marked: COUNTS.open });
    expect(service.bulkPending()).toBe(false);
    answerReload([], { ...COUNTS, open: 0 });
  });

  it('sends the same count once more with the fresh list time when a 409 comes and the fresh count is unchanged', () => {
    start();
    const results: MarkShownDoneResult[] = [];

    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));
    only('/api/notes/done').flush(null, CONFLICT);
    none('/api/notes/done');
    answerReload([note('a'), note('b')], { ...COUNTS, listedAtUtc: LISTED_LATER });

    const retry = only('/api/notes/done');
    expect(retry.request.body.count).toBe(COUNTS.open);
    expect(retry.request.body.listedAtUtc).toBe(LISTED_LATER);
    expect(retry.request.body.digest).toBe(OPEN_DIGEST);
    retry.flush({ marked: COUNTS.open });
    answerReload([], { ...COUNTS, open: 0, listedAtUtc: LISTED_LATER });

    expect(results).toEqual([{ kind: 'marked', marked: COUNTS.open }]);
    expect(service.bulkPending()).toBe(false);
  });

  it('tries only once: a second 409 reloads and asks the owner to confirm the number', () => {
    start();
    const results: MarkShownDoneResult[] = [];

    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));
    only('/api/notes/done').flush(null, CONFLICT);
    answerReload([note('a'), note('b')], { ...COUNTS, listedAtUtc: LISTED_LATER });
    only('/api/notes/done').flush(null, CONFLICT);
    answerReload([note('a'), note('b')], { ...COUNTS, listedAtUtc: LISTED_LATER });

    none('/api/notes/done');
    const fresh: BulkDoneTarget = { state: 'Open', count: COUNTS.open, listedAtUtc: LISTED_LATER, digest: OPEN_DIGEST };
    expect(results).toEqual([{ kind: 'changed', target: fresh }]);
    expect(service.bulkTarget()).toEqual(fresh);
  });

  it('does not send again on 409 when the fresh count differs, and gives the new number to confirm', () => {
    start();
    const results: MarkShownDoneResult[] = [];

    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));
    only('/api/notes/done').flush(null, CONFLICT);
    answerReload([note('a'), note('b'), note('c')], { ...COUNTS, open: 3, listedAtUtc: LISTED_LATER, openDigest: OTHER_OPEN_DIGEST });

    none('/api/notes/done');
    const fresh: BulkDoneTarget = { state: 'Open', count: 3, listedAtUtc: LISTED_LATER, digest: OTHER_OPEN_DIGEST };
    expect(results).toEqual([{ kind: 'changed', target: fresh }]);
    expect(service.bulkTarget()).toEqual(fresh);
  });

  it('does not send again on 409 when the count is the same but the digest differs (one note left, another came), and gives the fresh target', () => {
    start();
    const results: MarkShownDoneResult[] = [];

    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));
    only('/api/notes/done').flush(null, CONFLICT);
    answerReload([note('a'), note('c')], { ...COUNTS, listedAtUtc: LISTED_LATER, openDigest: OTHER_OPEN_DIGEST });

    none('/api/notes/done');
    expect(results).toEqual([{ kind: 'changed', target: { state: 'Open', count: COUNTS.open, listedAtUtc: LISTED_LATER, digest: OTHER_OPEN_DIGEST } }]);
  });

  it('reloads the counts on a 400 for the digest and asks the owner to confirm, without a second try', () => {
    start();
    const results: MarkShownDoneResult[] = [];

    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));
    only('/api/notes/done').flush({ status: 400, errors: { Digest: ['x'] } }, { status: 400, statusText: 'Bad Request' });
    answerReload([note('a'), note('b')], { ...COUNTS, listedAtUtc: LISTED_LATER });

    none('/api/notes/done');
    expect(results).toEqual([{ kind: 'changed', target: { state: 'Open', count: COUNTS.open, listedAtUtc: LISTED_LATER, digest: OPEN_DIGEST } }]);
  });

  it('does not send again on 409 when the counts cannot be read', () => {
    start();
    const results: MarkShownDoneResult[] = [];

    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));
    only('/api/notes/done').flush(null, CONFLICT);
    only('/api/notes').flush(pageOf([note('a'), note('b')]));
    only('/api/notes/counts').flush(null, { status: 500, statusText: 'Server Error' });

    none('/api/notes/done');
    expect(results).toEqual([{ kind: 'changed', target: null }]);
    expect(service.bulkTarget()).toBeNull();
  });

  it('reloads the counts on a 400 for the list time and asks the owner to confirm, without a second try', () => {
    start();
    const results: MarkShownDoneResult[] = [];

    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));
    only('/api/notes/done').flush({ status: 400, errors: { ListedAtUtc: ['x'] } }, { status: 400, statusText: 'Bad Request' });
    answerReload([note('a'), note('b')], { ...COUNTS, listedAtUtc: LISTED_LATER });

    none('/api/notes/done');
    expect(results).toEqual([{ kind: 'changed', target: { state: 'Open', count: COUNTS.open, listedAtUtc: LISTED_LATER, digest: OPEN_DIGEST } }]);
  });

  it('says failed on any other answer and reloads list and counts', () => {
    start();
    const results: MarkShownDoneResult[] = [];

    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));
    only('/api/notes/done').flush({ status: 400, errors: { Count: ['x'] } }, { status: 400, statusText: 'Bad Request' });
    answerReload([note('a'), note('b')]);
    service.markShownDone(openTarget(), service.filter()).subscribe((result) => results.push(result));
    only('/api/notes/done').error(new ProgressEvent('error'));
    answerReload([note('a'), note('b')]);

    none('/api/notes/done');
    expect(results).toEqual([
      { kind: 'failed', status: 400 },
      { kind: 'failed', status: 0 },
    ]);
  });
});
