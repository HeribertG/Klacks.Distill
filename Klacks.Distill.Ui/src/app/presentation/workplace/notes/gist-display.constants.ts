// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { GistKind } from '../../../domain/models/notes/gist-kind.type';
import { GistDisplay } from './gist-display.type';

export const GIST_DISPLAYS: Readonly<Record<GistKind, GistDisplay>> = {
  Summary: 'summary',
  Preview: 'quote',
  Template: 'notice',
  ContentLabel: 'label',
};

export const FALLBACK_GIST_DISPLAY: GistDisplay = 'summary';

export const OTHER_CONTENT_LABEL_KEY = 'notes.preview.other';
