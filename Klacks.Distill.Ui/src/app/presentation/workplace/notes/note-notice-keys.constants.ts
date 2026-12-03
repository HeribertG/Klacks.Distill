// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteNotice } from '../../../domain/models/notes/note-notice.type';

export const NOTE_NOTICE_KEYS: Readonly<Partial<Record<NoteNotice, string>>> = {
  PreviewRestrictedBySender: 'notes.notice.preview-restricted',
  DisappearingOrViewOnce: 'notes.notice.disappearing',
  DeletedBySender: 'notes.notice.deleted',
};
