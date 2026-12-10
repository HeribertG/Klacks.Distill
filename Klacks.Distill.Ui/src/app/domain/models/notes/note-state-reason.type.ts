// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type NoteStateReason =
  | 'DoneByYou'
  | 'ReadInSource'
  | 'GoneFromInbox'
  | 'HeldByAction'
  | 'HeldByDeadline'
  | 'KeptOpenByYou'
  | 'DeletedInSource'
  | 'AnsweredInSource'
  | 'AnsweredTaskOpen';
