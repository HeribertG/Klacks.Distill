// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the notes filter from the query parameters of the address and writes a filter change back as query parameters,
 * so a bookmark, a reload and the back button keep the filters. The state tab (`state`, default Open, left out of the
 * address) and the age filter (`older`, days) live there too; the tab is not a filter: it does not make a selection active
 * and reset keeps it. An importance, kind, deadline or order the UI does not
 * know is dropped; the account id is taken as it is (the account list may still be loading). The default order is left
 * out of the address. The search term "q" belongs to the header search and is only read here, never written.
 * @param read - Returns the value of one query parameter, or null when it is missing
 * @param change - The filter fields that changed; a field that is not named stays in the address as it is
 * @param filter - A selection; it is active when any filter or the search term is set (the order does not count)
 */
import { DEADLINE_NO_VALUE, DEADLINE_YES_VALUE, DEFAULT_NOTE_SORT, IMPORTANCE_OPTIONS, NOTE_FILTER_QUERY, NOTE_KINDS, NOTE_SORTS } from '../constants/note-filter.constants';
import { DEFAULT_NOTE_STATE, NOTE_STATE_FILTERS, RECEIVED_OLDER_THAN_DAYS } from '../constants/note-state.constants';
import { SEARCH_QUERY_PARAMETER } from '../constants/search.constants';
import { NoteFilterChange, NoteFilterSelection } from '../models/notes/note-filter-selection.type';
import { normalizeSearchText } from './search-text.helper';

export type QueryValues = Record<string, string | null>;

export const NOTE_FILTER_RESET_QUERY: Readonly<QueryValues> = {
  [NOTE_FILTER_QUERY.importance]: null,
  [NOTE_FILTER_QUERY.kind]: null,
  [NOTE_FILTER_QUERY.account]: null,
  [NOTE_FILTER_QUERY.deadline]: null,
  [NOTE_FILTER_QUERY.older]: null,
  [SEARCH_QUERY_PARAMETER]: null,
};

export function noteFilterFromQuery(read: (name: string) => string | null): NoteFilterSelection {
  const importance = read(NOTE_FILTER_QUERY.importance);
  const deadline = read(NOTE_FILTER_QUERY.deadline);
  return {
    minImportance: IMPORTANCE_OPTIONS.find((option) => String(option) === importance) ?? null,
    kind: NOTE_KINDS.find((kind) => kind === read(NOTE_FILTER_QUERY.kind)) ?? null,
    accountId: read(NOTE_FILTER_QUERY.account) || null,
    hasDeadline: deadline === DEADLINE_YES_VALUE ? true : deadline === DEADLINE_NO_VALUE ? false : null,
    olderThanDays: RECEIVED_OLDER_THAN_DAYS.find((days) => String(days) === read(NOTE_FILTER_QUERY.older)) ?? null,
    state: NOTE_STATE_FILTERS.find((state) => state === read(NOTE_FILTER_QUERY.state)) ?? DEFAULT_NOTE_STATE,
    sort: NOTE_SORTS.find((sort) => sort === read(NOTE_FILTER_QUERY.sort)) ?? DEFAULT_NOTE_SORT,
    search: normalizeSearchText(read(SEARCH_QUERY_PARAMETER) ?? ''),
  };
}

export function noteFilterQuery(change: NoteFilterChange): QueryValues {
  const query: QueryValues = {};
  if ('minImportance' in change) query[NOTE_FILTER_QUERY.importance] = typeof change.minImportance === 'number' ? String(change.minImportance) : null;
  if ('kind' in change) query[NOTE_FILTER_QUERY.kind] = change.kind ?? null;
  if ('accountId' in change) query[NOTE_FILTER_QUERY.account] = change.accountId ?? null;
  if ('hasDeadline' in change) query[NOTE_FILTER_QUERY.deadline] = deadlineValue(change.hasDeadline);
  if ('olderThanDays' in change) query[NOTE_FILTER_QUERY.older] = typeof change.olderThanDays === 'number' ? String(change.olderThanDays) : null;
  if ('state' in change) query[NOTE_FILTER_QUERY.state] = change.state === undefined || change.state === DEFAULT_NOTE_STATE ? null : change.state;
  if ('sort' in change) query[NOTE_FILTER_QUERY.sort] = change.sort === undefined || change.sort === DEFAULT_NOTE_SORT ? null : change.sort;
  return query;
}

export function hasActiveNoteFilter(filter: NoteFilterSelection): boolean {
  return filter.minImportance !== null || filter.kind !== null || filter.accountId !== null || filter.hasDeadline !== null || filter.olderThanDays !== null || !!filter.search;
}

export function sameNoteFilter(left: NoteFilterSelection, right: NoteFilterSelection): boolean {
  return (
    left.minImportance === right.minImportance &&
    left.kind === right.kind &&
    left.accountId === right.accountId &&
    left.hasDeadline === right.hasDeadline &&
    left.olderThanDays === right.olderThanDays &&
    left.state === right.state &&
    left.sort === right.sort &&
    (left.search ?? '') === (right.search ?? '')
  );
}

function deadlineValue(hasDeadline: boolean | null | undefined): string | null {
  if (hasDeadline === true) return DEADLINE_YES_VALUE;
  return hasDeadline === false ? DEADLINE_NO_VALUE : null;
}
