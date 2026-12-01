// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteOpenLinkKind } from './note-open-link-kind.type';

export interface MailOpenLinkResolved {
  readonly linkKind: NoteOpenLinkKind;
  readonly url: string;
}
