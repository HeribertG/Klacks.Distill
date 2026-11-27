// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the label for a note made without AI whose gist is one of the eight label values of the API for a
 * message without text (photo, file, voice, video, sticker, poll, location, other); null for any other gist, which the page
 * then shows as plain text. Only a note made without AI can carry such a value, so the gist of a distilled note is never
 * looked up, and an unknown value, a name from the prototype chain or an i18n key of the UI is never translated.
 * @param gist - The gist of the note
 * @param withoutAi - True when the note was made by a fixed rule without AI
 */
import { NOTIFY_PREVIEW_KEYS } from '../constants/notify-preview-keys.constants';

export function notifyPreviewLabelKey(gist: string, withoutAi: boolean): string | null {
  if (!withoutAi || !Object.hasOwn(NOTIFY_PREVIEW_KEYS, gist)) return null;
  return NOTIFY_PREVIEW_KEYS[gist];
}
