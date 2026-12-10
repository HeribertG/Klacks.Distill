// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Picks the tooltip and the accessible-name text keys of a note's open button by what it opens: Outlook (resolved on request, also
 * once a set-up offer was completed),
 * a Gmail search, Outlook on the web at the inbox (a Microsoft mailbox whose owner said "do not ask again"), only a mailbox start page, a Mastodon post, a reply on Hacker News, a post on a Discourse forum, a note or chat message on a Misskey server, a Telegram message, the Telegram program only or, for every other exact link, a Slack message. The accessible
 * name takes the topic of the note as a parameter.
 * @param note - The note the button belongs to
 */
import { DISCOURSE_PLATFORM, HACKER_NEWS_PLATFORM, MASTODON_PLATFORM, MISSKEY_PLATFORM, TELEGRAM_PLATFORM } from '../../../domain/constants/chat-platforms.constants';
import { OUTLOOK_INBOX_HOSTS } from '../../../domain/constants/open-link-hosts.constants';
import { safeHttpsUrl } from '../../../domain/helpers/safe-https-url.helper';
import { NoteListItem } from '../../../domain/models/notes/note-list-item.interface';
import { NoteOpenKeys } from './note-open-keys.interface';

const OUTLOOK_KEYS: NoteOpenKeys = { title: 'notes.open-original-outlook', label: 'notes.open-original-outlook-label' };
const SEARCH_KEYS: NoteOpenKeys = { title: 'notes.open-search', label: 'notes.open-search-label' };
const MAILBOX_KEYS: NoteOpenKeys = { title: 'notes.open-mailbox', label: 'notes.open-mailbox-label' };
const OUTLOOK_INBOX_KEYS: NoteOpenKeys = { title: 'notes.open-outlook-inbox', label: 'notes.open-outlook-inbox-label' };
const TELEGRAM_KEYS: NoteOpenKeys = { title: 'notes.open-in-telegram', label: 'notes.open-original-label-telegram' };
const TELEGRAM_APP_KEYS: NoteOpenKeys = { title: 'notes.open-telegram-app', label: 'notes.open-telegram-app-label' };
const MASTODON_KEYS: NoteOpenKeys = { title: 'notes.open-in-mastodon', label: 'notes.open-original-label-mastodon' };
const HACKER_NEWS_KEYS: NoteOpenKeys = { title: 'notes.open-in-hacker-news', label: 'notes.open-original-label-hacker-news' };
const DISCOURSE_KEYS: NoteOpenKeys = { title: 'notes.open-in-discourse', label: 'notes.open-original-label-discourse' };
const MISSKEY_KEYS: NoteOpenKeys = { title: 'notes.open-in-misskey', label: 'notes.open-original-label-misskey' };
const SLACK_KEYS: NoteOpenKeys = { title: 'notes.open-in-slack', label: 'notes.open-original-label' };

export function noteOpenKeys(note: NoteListItem): NoteOpenKeys {
  if (note.openVia === 'OnRequest' || note.openVia === 'SetUp') return OUTLOOK_KEYS;
  if (note.openLinkKind === 'Search') return SEARCH_KEYS;
  if (note.openLinkKind === 'Mailbox') return isOutlookInbox(note) ? OUTLOOK_INBOX_KEYS : MAILBOX_KEYS;
  if (note.openLinkKind === 'App') return TELEGRAM_APP_KEYS;
  if (note.platform === MASTODON_PLATFORM) return MASTODON_KEYS;
  if (note.platform === HACKER_NEWS_PLATFORM) return HACKER_NEWS_KEYS;
  if (note.platform === DISCOURSE_PLATFORM) return DISCOURSE_KEYS;
  if (note.platform === MISSKEY_PLATFORM) return MISSKEY_KEYS;
  return note.platform === TELEGRAM_PLATFORM ? TELEGRAM_KEYS : SLACK_KEYS;
}

function isOutlookInbox(note: NoteListItem): boolean {
  return note.openUrl !== null && safeHttpsUrl(note.openUrl, OUTLOOK_INBOX_HOSTS) !== null;
}
