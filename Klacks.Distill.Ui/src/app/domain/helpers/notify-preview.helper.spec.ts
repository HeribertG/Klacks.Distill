// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { notifyPreviewLabelKey } from './notify-preview.helper';

describe('notifyPreviewLabelKey', () => {
  it.each([
    ['preview.photo', 'notes.preview.photo'],
    ['preview.file', 'notes.preview.file'],
    ['preview.voice', 'notes.preview.voice'],
    ['preview.video', 'notes.preview.video'],
    ['preview.sticker', 'notes.preview.sticker'],
    ['preview.poll', 'notes.preview.poll'],
    ['preview.location', 'notes.preview.location'],
    ['preview.other', 'notes.preview.other'],
  ])('maps the label value %s of a note without AI to the UI text %s', (gist, key) => {
    expect(notifyPreviewLabelKey(gist, true)).toBe(key);
  });

  it.each(['Hallo, kommst du morgen?', 'preview.unknown', 'notes.title', 'errors.generic', 'notes.preview.photo', ' preview.photo', 'preview.photo.', 'Preview.Photo'])(
    'shows the gist %j of a note without AI as text',
    (gist) => {
      expect(notifyPreviewLabelKey(gist, true)).toBeNull();
    },
  );

  it.each(['constructor', 'toString', '__proto__', 'hasOwnProperty', 'valueOf'])('never takes the name %s from the prototype chain for a label', (gist) => {
    expect(notifyPreviewLabelKey(gist, true)).toBeNull();
  });

  it('never maps the gist of a distilled note, even when it equals a label value', () => {
    expect(notifyPreviewLabelKey('preview.photo', false)).toBeNull();
  });
});
