// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { hasActiveNoteFilter, NOTE_FILTER_RESET_QUERY, noteFilterFromQuery, noteFilterQuery, noteStateQuery, sameNoteFilter } from './note-filter-query.helper';

const reader =
  (values: Record<string, string>) =>
  (name: string): string | null =>
    Object.hasOwn(values, name) ? values[name] : null;

describe('noteFilterFromQuery', () => {
  it('reads every filter, the order and the trimmed search term', () => {
    expect(noteFilterFromQuery(reader({ importance: '3', kind: 'Reply', account: 'a-1', deadline: 'yes', sort: 'Received', q: '  anna  ', older: '7', state: 'Done', read: 'yes' }))).toEqual({
      minImportance: 3,
      kind: 'Reply',
      accountId: 'a-1',
      hasDeadline: true,
      olderThanDays: 7,
      state: 'Done',
      readOrMoved: true,
      sort: 'Received',
      search: 'anna',
    });
  });

  it('gives the default selection for an empty address', () => {
    expect(noteFilterFromQuery(reader({}))).toEqual({
      minImportance: null,
      kind: null,
      accountId: null,
      hasDeadline: null,
      olderThanDays: null,
      state: 'Open',
      readOrMoved: false,
      sort: 'Importance',
      search: '',
    });
  });

  it('reads an old address of the former tab "Stepped back" as Done with "read or moved"', () => {
    const selection = noteFilterFromQuery(reader({ state: 'SteppedBack' }));

    expect([selection.state, selection.readOrMoved]).toEqual(['Done', true]);
  });

  it('reads "no" as notes without a deadline', () => {
    expect(noteFilterFromQuery(reader({ deadline: 'no' })).hasDeadline).toBe(false);
  });

  it.each([
    ['importance', '7', 'minImportance', null],
    ['importance', '2.5', 'minImportance', null],
    ['kind', 'toString', 'kind', null],
    ['deadline', 'maybe', 'hasDeadline', null],
    ['sort', '__proto__', 'sort', 'Importance'],
    ['account', '', 'accountId', null],
    ['older', '3', 'olderThanDays', null],
    ['state', 'Archived', 'state', 'Open'],
    ['state', 'toString', 'state', 'Open'],
    ['read', 'no', 'readOrMoved', false],
  ] as const)('drops the unknown value %s=%s', (name, value, field, expected) => {
    expect(noteFilterFromQuery(reader({ [name]: value }))[field]).toBe(expected);
  });
});

describe('noteFilterQuery', () => {
  it('writes only the fields that changed', () => {
    expect(noteFilterQuery({ kind: 'Request' })).toEqual({ kind: 'Request' });
  });

  it('writes every field in the address form and removes an unset one', () => {
    expect(noteFilterQuery({ minImportance: 4, accountId: 'a-1', hasDeadline: false, sort: 'Received' })).toEqual({
      importance: '4',
      account: 'a-1',
      deadline: 'no',
      sort: 'Received',
    });
    expect(noteFilterQuery({ minImportance: null, kind: null, accountId: null, hasDeadline: null })).toEqual({
      importance: null,
      kind: null,
      account: null,
      deadline: null,
    });
  });

  it('leaves the default order out of the address', () => {
    expect(noteFilterQuery({ sort: 'Importance' })).toEqual({ sort: null });
  });

  it('writes the tab and the age, and leaves the open tab out of the address', () => {
    expect(noteFilterQuery({ state: 'Done', olderThanDays: 30 })).toEqual({ state: 'Done', older: '30' });
    expect(noteFilterQuery({ state: 'Open', olderThanDays: null })).toEqual({ state: null, older: null });
  });

  it('writes "read or moved" as read=yes and removes it when it is off', () => {
    expect(noteFilterQuery({ readOrMoved: true })).toEqual({ read: 'yes' });
    expect(noteFilterQuery({ readOrMoved: false })).toEqual({ read: null });
  });

  it('reads back what it writes', () => {
    const change = { minImportance: 2, kind: 'Notification', accountId: 'a-2', hasDeadline: true, olderThanDays: 30, state: 'Done', readOrMoved: true, sort: 'Received' } as const;
    const written = noteFilterQuery(change);
    expect(noteFilterFromQuery((name) => written[name] ?? null)).toEqual({ ...change, search: '' });
  });
});

describe('NOTE_FILTER_RESET_QUERY', () => {
  it('removes every filter and the search term but keeps the order, and keeps the tab', () => {
    expect(Object.keys(NOTE_FILTER_RESET_QUERY).sort()).toEqual(['account', 'deadline', 'importance', 'kind', 'older', 'q', 'read']);
    expect(Object.values(NOTE_FILTER_RESET_QUERY).every((value) => value === null)).toBe(true);
  });
});

describe('sameNoteFilter', () => {
  const base = noteFilterFromQuery(reader({}));

  it('treats a missing search like an empty one', () => {
    expect(sameNoteFilter({ ...base, search: undefined }, base)).toBe(true);
  });

  it('sees a change in any field', () => {
    expect(sameNoteFilter(base, { ...base, accountId: 'a-1' })).toBe(false);
    expect(sameNoteFilter(base, { ...base, sort: 'Received' })).toBe(false);
    expect(sameNoteFilter(base, { ...base, search: 'x' })).toBe(false);
    expect(sameNoteFilter(base, { ...base, state: 'Done' })).toBe(false);
    expect(sameNoteFilter(base, { ...base, olderThanDays: 7 })).toBe(false);
    expect(sameNoteFilter(base, { ...base, readOrMoved: true })).toBe(false);
  });
});

describe('hasActiveNoteFilter', () => {
  const base = noteFilterFromQuery(reader({}));

  it('is not active for the default selection, and the order alone does not count', () => {
    expect(hasActiveNoteFilter(base)).toBe(false);
    expect(hasActiveNoteFilter({ ...base, sort: 'Received' })).toBe(false);
  });

  it.each([{ minImportance: 1 }, { kind: 'Reply' }, { accountId: 'a-1' }, { hasDeadline: false }, { olderThanDays: 7 }, { search: 'anna' }] as const)('is active with %o', (change) => {
    expect(hasActiveNoteFilter({ ...base, ...change })).toBe(true);
  });

  it('is not active for a tab alone', () => {
    expect(hasActiveNoteFilter({ ...base, state: 'Done' })).toBe(false);
  });

  it('counts "read or moved" under Done and All, never under Open, where it has no effect', () => {
    expect(hasActiveNoteFilter({ ...base, state: 'Done', readOrMoved: true })).toBe(true);
    expect(hasActiveNoteFilter({ ...base, state: 'All', readOrMoved: true })).toBe(true);
    expect(hasActiveNoteFilter({ ...base, state: 'Open', readOrMoved: true })).toBe(false);
  });
});

describe('noteStateQuery', () => {
  it.each([
    ['Open', false, 'Open'],
    ['Open', true, 'Open'],
    ['Done', false, 'Done'],
    ['Done', true, 'SteppedBack'],
    ['All', false, 'All'],
    ['All', true, 'SteppedBack'],
  ] as const)('asks under %s with "read or moved" %s for the state %s', (state, readOrMoved, expected) => {
    expect(noteStateQuery({ state, readOrMoved })).toBe(expected);
  });
});
