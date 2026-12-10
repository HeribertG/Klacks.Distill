// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The browser-side check of the open links of a note, the second check after the API's. A note offers an open action only when
 * the API names a link kind (openLinkKind); without one there is no button. directOpenLink returns the address of a direct link
 * only when it passes the allow-list of its kind and platform: an exact link must be a Slack permalink on a Slack note, a
 * Telegram supergroup link on a Telegram note, a post of the account's own instance on a Mastodon note (the host of the instance
 * comes from the account list; without it a Mastodon note has no link), an item of news.ycombinator.com on a Hacker News note, a post of the account's own forum on a Discourse note (the host comes from the account list as for Mastodon) or a note or chat message on the account's own server on a Misskey note (the host likewise), a search link must be on Gmail, a mailbox link on Gmail, a webmail host of the
 * table or an Outlook on the web start page, an app link must be "tg://user?id=<id>" on a Telegram note (it starts the program only); anything else, and every link resolved on request, gives null. noteOpenAction says which button a note gets ('set-up' for a Microsoft mail whose open links in Outlook must be set up first); hasOpenControl says whether a note has any open control, the button's action or a service entry link. safeOutlookUrl
 * accepts an address the API resolved only on an Outlook on the web host, path "/owa/", with a query and without a fragment.
 * @param note - The note from the list
 * @param instanceHost - The instance host of the note's account for a Mastodon note, null when it is not known
 * @param value - The address the resolve route answered
 */
import { GMAIL_WEB_HOSTS, MAILBOX_WEB_HOSTS, OUTLOOK_WEB_HOSTS, OUTLOOK_WEB_PATH } from '../constants/open-link-hosts.constants';
import { DISCOURSE_PLATFORM, HACKER_NEWS_PLATFORM, MASTODON_PLATFORM, MISSKEY_PLATFORM, SLACK_PLATFORM, TELEGRAM_PLATFORM } from '../constants/chat-platforms.constants';
import { NoteListItem } from '../models/notes/note-list-item.interface';
import { NoteOpenAction } from '../models/notes/note-open-action.type';
import { isChatMessage } from './chat-message.helper';
import { safeDiscourseOpenUrl } from './discourse-open-url.helper';
import { safeMisskeyOpenUrl } from './misskey-open-url.helper';
import { safeHackerNewsOpenUrl } from './hacker-news-open-url.helper';
import { safeMastodonOpenUrl } from './mastodon-open-url.helper';
import { safeHttpsUrl } from './safe-https-url.helper';
import { serviceEntryLink } from './service-entry-link.helper';
import { safeSlackOpenUrl } from './slack-open-url.helper';
import { safeTelegramAppUrl, safeTelegramOpenUrl } from './telegram-open-url.helper';

const EMPTY_QUERY_LENGTH = 1;
const NO_FRAGMENT = '';

export function directOpenLink(note: NoteListItem, instanceHost: string | null = null): string | null {
  if (note.openUrl === null || note.openVia !== 'Direct') return null;
  switch (note.openLinkKind) {
    case 'Exact':
      return exactChatLink(note, note.openUrl, instanceHost);
    case 'Search':
      return isChatMessage(note.platform, note.chatContext) ? null : safeHttpsUrl(note.openUrl, GMAIL_WEB_HOSTS);
    case 'Mailbox':
      return isChatMessage(note.platform, note.chatContext) ? null : safeHttpsUrl(note.openUrl, MAILBOX_WEB_HOSTS);
    case 'App':
      return note.platform === TELEGRAM_PLATFORM ? safeTelegramAppUrl(note.openUrl) : null;
    default:
      return null;
  }
}

export function noteOpenAction(note: NoteListItem, instanceHost: string | null = null): NoteOpenAction {
  if (note.openVia === 'OnRequest' || note.openVia === 'SetUp') {
    if (note.openLinkKind !== 'Exact' || isChatMessage(note.platform, note.chatContext)) return 'none';
    return note.openVia === 'OnRequest' ? 'on-request' : 'set-up';
  }
  return directOpenLink(note, instanceHost) === null ? 'none' : 'direct';
}

export function hasOpenControl(note: NoteListItem, instanceHost: string | null): boolean {
  return noteOpenAction(note, instanceHost) !== 'none' || serviceEntryLink(note) !== null;
}

export function safeOutlookUrl(value: string): string | null {
  const checked = safeHttpsUrl(value, OUTLOOK_WEB_HOSTS);
  if (checked === null) return null;
  const url = new URL(checked);
  return url.pathname === OUTLOOK_WEB_PATH && url.search.length > EMPTY_QUERY_LENGTH && url.hash === NO_FRAGMENT ? checked : null;
}

function exactChatLink(note: NoteListItem, openUrl: string, instanceHost: string | null): string | null {
  if (note.platform === SLACK_PLATFORM) return safeSlackOpenUrl(openUrl);
  if (note.platform === TELEGRAM_PLATFORM) return safeTelegramOpenUrl(openUrl);
  if (note.platform === MASTODON_PLATFORM) return safeMastodonOpenUrl(openUrl, instanceHost);
  if (note.platform === HACKER_NEWS_PLATFORM) return safeHackerNewsOpenUrl(openUrl);
  if (note.platform === DISCOURSE_PLATFORM) return safeDiscourseOpenUrl(openUrl, instanceHost);
  if (note.platform === MISSKEY_PLATFORM) return safeMisskeyOpenUrl(openUrl, instanceHost);
  return null;
}
