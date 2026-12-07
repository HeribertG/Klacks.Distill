// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { RECEIVED_OLDER_THAN_DAYS } from '../../../domain/constants/note-state.constants';
import { NoteAction } from '../../../domain/models/notes/note-action.type';
import { NoteStateFilter } from '../../../domain/models/notes/note-state-filter.type';
import { NoteStateReason } from '../../../domain/models/notes/note-state-reason.type';

export const NOTE_STATE_PANEL_ID = 'note-state-panel';
const NOTE_STATE_TAB_ID_PREFIX = 'note-state-tab-';
export const noteStateTabId = (state: NoteStateFilter): string => `${NOTE_STATE_TAB_ID_PREFIX}${state}`;

export const NOTE_STATE_TAB_NAMED_COUNT_KEY = 'notes.state.tab-named-count';

export const NOTE_STATE_TAB_KEYS: Readonly<Record<NoteStateFilter, string>> = {
  Open: 'notes.state.tab.open',
  SteppedBack: 'notes.state.tab.stepped-back',
  Done: 'notes.state.tab.done',
  All: 'notes.state.tab.all',
};

export const NOTE_ACTION_TITLE_KEYS: Readonly<Record<NoteAction, string>> = {
  done: 'notes.state.action-title.done',
  reopen: 'notes.state.action.reopen',
  'keep-open': 'notes.state.action.keep-open',
  release: 'notes.state.action.release',
};

export const NOTE_ACTION_LABEL_KEYS: Readonly<Record<NoteAction, string>> = {
  done: 'notes.state.action-label.done',
  reopen: 'notes.state.action-label.reopen',
  'keep-open': 'notes.state.action-label.keep-open',
  release: 'notes.state.action-label.release',
};

export const NOTE_STATE_REASON_KEYS: Readonly<Record<Exclude<NoteStateReason, 'ReadInSource'>, string>> = {
  DoneByYou: 'notes.state.reason.done-by-you',
  GoneFromInbox: 'notes.state.reason.gone-from-inbox',
  HeldByAction: 'notes.state.reason.held-by-action',
  HeldByDeadline: 'notes.state.reason.held-by-deadline',
  KeptOpenByYou: 'notes.state.reason.kept-open-by-you',
};

export const HELD_WHEN_GONE_KEYS: Readonly<Partial<Record<NoteStateReason, string>>> = {
  HeldByAction: 'notes.state.reason.held-by-action-gone',
  HeldByDeadline: 'notes.state.reason.held-by-deadline-gone',
};

export const READ_IN_SOURCE_KEYS: Readonly<Record<string, string>> = {
  Mail: 'notes.state.reason.read-in-mail',
  Slack: 'notes.state.reason.read-in-slack',
  Telegram: 'notes.state.reason.read-in-telegram',
  Mastodon: 'notes.state.reason.read-in-mastodon',
};

export const READ_IN_SOURCE_FALLBACK_KEY = 'notes.state.reason.read-in-source';

export const EMPTY_KEY = 'notes.empty';
export const EMPTY_FILTERED_KEY = 'notes.empty-filtered';
export const EMPTY_STATE_KEYS: Readonly<Record<NoteStateFilter, string>> = {
  Open: 'notes.state.empty-open',
  SteppedBack: 'notes.state.empty-stepped-back',
  Done: 'notes.state.empty-done',
  All: 'notes.empty',
};

export const OLDER_THAN_KEYS: Readonly<Record<(typeof RECEIVED_OLDER_THAN_DAYS)[number], string>> = {
  1: 'notes.filter.older-1',
  7: 'notes.filter.older-7',
  30: 'notes.filter.older-30',
};

export const DONE_TOAST_KEY = 'notes.state.toast.done';
export const UNDO_ACTION_KEY = 'notes.state.toast.undo';
export const REOPENED_TOAST_KEY = 'notes.state.toast.reopened';
export const KEPT_OPEN_TOAST_KEY = 'notes.state.toast.kept-open';
export const RELEASED_TOAST_KEY = 'notes.state.toast.released';
export const GONE_TOAST_KEY = 'notes.state.toast.gone';
export const FAILED_TOAST_KEY = 'notes.state.toast.failed';

export const BULK_COMMAND_KEY = 'notes.state.bulk-command';
export const BULK_COMMAND_IDLE_KEY = 'notes.state.bulk-command-idle';
export const BULK_TITLE_KEY = 'notes.state.bulk-title';
export const BULK_QUESTION_KEY = 'notes.state.bulk-question';
export const BULK_QUESTION_ONE_KEY = 'notes.state.bulk-question-one';
export const BULK_QUESTION_CHANGED_KEY = 'notes.state.bulk-question-changed';
export const BULK_QUESTION_CHANGED_ONE_KEY = 'notes.state.bulk-question-changed-one';
export const BULK_CONFIRM_KEY = 'notes.state.bulk-confirm';
export const BULK_DONE_TOAST_KEY = 'notes.state.toast.bulk-done';
export const BULK_DONE_ONE_TOAST_KEY = 'notes.state.toast.bulk-done-one';
export const BULK_CHANGED_TOAST_KEY = 'notes.state.toast.bulk-changed';

export const UNDO_TOAST_DELAY_MS = 8000;
export const DONE_SHORTCUT_KEY = 'e';
