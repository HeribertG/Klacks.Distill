// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AppPaths } from '../../../domain/constants/app-paths.constants';
import { DEADLINE_YES_VALUE, NEWEST_NOTE_SORT, NOTE_FILTER_QUERY } from '../../../domain/constants/note-filter.constants';
import { NOTE_STATE_ALL } from '../../../domain/constants/note-state.constants';

export const DASHBOARD_LINKS = {
  notes: `/${AppPaths.NOTES}`,
  run: `/${AppPaths.RUN}`,
  accounts: `/${AppPaths.MAILBOXES}`,
  messages: `/${AppPaths.MESSAGES}`,
  aiSettings: `/${AppPaths.AI_SETTINGS}`,
} as const;

export const NEW_NOTES_QUERY: Readonly<Record<string, string>> = { [NOTE_FILTER_QUERY.sort]: NEWEST_NOTE_SORT };
export const WRITTEN_NOTES_QUERY: Readonly<Record<string, string>> = { [NOTE_FILTER_QUERY.sort]: NEWEST_NOTE_SORT, [NOTE_FILTER_QUERY.state]: NOTE_STATE_ALL };
export const DEADLINE_NOTES_QUERY: Readonly<Record<string, string>> = { [NOTE_FILTER_QUERY.deadline]: DEADLINE_YES_VALUE };
