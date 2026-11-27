// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteKind } from '../../../domain/models/notes/note-kind.type';

export const NOTE_KIND_KEYS: Readonly<Record<NoteKind, string>> = {
  Request: 'note-kind.request',
  Reply: 'note-kind.reply',
  Notification: 'note-kind.notification',
};

export const UNKNOWN_NOTE_KIND_KEY = 'note-kind.other';
