// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export interface NoteOpenLinkText {
  readonly messageKey: string;
  readonly messageParams?: Readonly<Record<string, number>>;
}
