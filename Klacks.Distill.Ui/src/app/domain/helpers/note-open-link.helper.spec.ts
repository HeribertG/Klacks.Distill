// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { NoteListItem } from '../models/notes/note-list-item.interface';
import { directOpenLink, hasOpenControl, noteOpenAction, safeOutlookUrl } from './note-open-link.helper';

const OUTLOOK = 'https://outlook.live.com/owa/?ItemID=AQMk%3D&exvsurl=1&viewmodel=ReadMessageItem';
const GMAIL_SEARCH = 'https://mail.google.com/mail/u/?authuser=me%40gmail.com#search/in%3Aanywhere%20rfc822msgid%3Aabc%40example.org';
const GMAIL_START = 'https://mail.google.com/mail/u/?authuser=me%40gmail.com';
const GMX = 'https://www.gmx.net/mail/';
const SLACK = 'https://team.slack.com/archives/D1/p1';
const TELEGRAM = 'https://t.me/c/1234567890/88';
const MASTODON = 'https://mastodon.example/web/statuses/112233';
const INSTANCE = 'mastodon.example';
const HACKER_NEWS = 'https://news.ycombinator.com/item?id=2921983';
const DISCOURSE = 'https://forum.example/p/4711';
const FORUM = 'forum.example';
const MISSKEY_NOTE = 'https://misskey.example/notes/9abcdefghi';
const MISSKEY_CHAT = 'https://misskey.example/chat/messages/9abcdefghk';
const MISSKEY_SERVER = 'misskey.example';

const note = (overrides: Partial<NoteListItem>): NoteListItem =>
  ({
    messageRefId: 'ref-1',
    sourceAccountId: 'a-1',
    sourceAccountName: 'Privat',
    platform: 'Mail',
    chatContext: null,
    openUrl: null,
    ...overrides,
  }) as NoteListItem;

const direct = (kind: 'Exact' | 'Search' | 'Mailbox', openUrl: string, extra: Partial<NoteListItem> = {}): NoteListItem =>
  note({ openUrl, openLinkKind: kind, openVia: 'Direct', ...extra });

describe('note open links', () => {
  describe('directOpenLink', () => {
    it('accepts the exact link of a Slack and of a Telegram note', () => {
      expect(directOpenLink(direct('Exact', SLACK, { platform: 'Slack', chatContext: 'DirectMessage' }))).toBe(SLACK);
      expect(directOpenLink(direct('Exact', TELEGRAM, { platform: 'Telegram', chatContext: 'Mention' }))).toBe(TELEGRAM);
    });

    it('accepts the exact link of a Mastodon note only on the host of the instance of its account', () => {
      const post = direct('Exact', MASTODON, { platform: 'Mastodon', chatContext: 'Mention' });

      expect(directOpenLink(post, INSTANCE)).toBe(MASTODON);
      expect(directOpenLink(post, 'other.example')).toBeNull();
      expect(directOpenLink(post, null)).toBeNull();
      expect(directOpenLink(post)).toBeNull();
      expect(noteOpenAction(post, INSTANCE)).toBe('direct');
      expect(noteOpenAction(post, null)).toBe('none');
    });

    it('accepts the exact link of a Hacker News note on news.ycombinator.com only, and needs no instance host', () => {
      const reply = direct('Exact', HACKER_NEWS, { platform: 'HackerNews', chatContext: 'Reply' });

      expect(directOpenLink(reply)).toBe(HACKER_NEWS);
      expect(noteOpenAction(reply)).toBe('direct');
      expect(directOpenLink(direct('Exact', 'https://evil.example/item?id=1', { platform: 'HackerNews', chatContext: 'Reply' }))).toBeNull();
      expect(directOpenLink(direct('Exact', MASTODON, { platform: 'HackerNews', chatContext: 'Reply' }), INSTANCE)).toBeNull();
    });

    it('accepts the exact link of a Discourse note only on the host of its own forum, and needs that host', () => {
      const post = direct('Exact', DISCOURSE, { platform: 'Discourse', chatContext: 'Mention' });

      expect(directOpenLink(post, FORUM)).toBe(DISCOURSE);
      expect(noteOpenAction(post, FORUM)).toBe('direct');
      expect(directOpenLink(post, 'other.example')).toBeNull();
      expect(directOpenLink(post, null)).toBeNull();
      expect(noteOpenAction(post, null)).toBe('none');
      expect(directOpenLink(direct('Exact', 'https://evil.example/p/1', { platform: 'Discourse', chatContext: 'Mention' }), FORUM)).toBeNull();
    });

    it('never takes a Discourse address for a Slack, Telegram, Mastodon, Hacker News or mail note, nor another address for a Discourse note', () => {
      expect(directOpenLink(direct('Exact', DISCOURSE, { platform: 'Slack' }), FORUM)).toBeNull();
      expect(directOpenLink(direct('Exact', DISCOURSE, { platform: 'Telegram' }), FORUM)).toBeNull();
      expect(directOpenLink(direct('Exact', DISCOURSE, { platform: 'Mastodon' }), FORUM)).toBeNull();
      expect(directOpenLink(direct('Exact', DISCOURSE, { platform: 'HackerNews' }), FORUM)).toBeNull();
      expect(directOpenLink(direct('Exact', DISCOURSE, { platform: 'Mail' }), FORUM)).toBeNull();
      expect(directOpenLink(direct('Exact', HACKER_NEWS, { platform: 'Discourse' }), FORUM)).toBeNull();
      expect(directOpenLink(direct('Exact', MASTODON, { platform: 'Discourse' }), FORUM)).toBeNull();
    });

    it('accepts the exact link of a Misskey note or chat message only on the host of its own server, and needs that host', () => {
      const mention = direct('Exact', MISSKEY_NOTE, { platform: 'Misskey', chatContext: 'Mention' });
      const chat = direct('Exact', MISSKEY_CHAT, { platform: 'Misskey', chatContext: 'DirectMessage' });

      expect(directOpenLink(mention, MISSKEY_SERVER)).toBe(MISSKEY_NOTE);
      expect(directOpenLink(chat, MISSKEY_SERVER)).toBe(MISSKEY_CHAT);
      expect(noteOpenAction(mention, MISSKEY_SERVER)).toBe('direct');
      expect(directOpenLink(mention, 'other.example')).toBeNull();
      expect(directOpenLink(mention, null)).toBeNull();
      expect(noteOpenAction(mention, null)).toBe('none');
    });

    it('never takes a Misskey address for another note, nor another address for a Misskey note', () => {
      expect(directOpenLink(direct('Exact', MISSKEY_NOTE, { platform: 'Mastodon' }), MISSKEY_SERVER)).toBeNull();
      expect(directOpenLink(direct('Exact', MISSKEY_NOTE, { platform: 'Discourse' }), MISSKEY_SERVER)).toBeNull();
      expect(directOpenLink(direct('Exact', MISSKEY_NOTE, { platform: 'Mail' }), MISSKEY_SERVER)).toBeNull();
      expect(directOpenLink(direct('Exact', 'https://misskey.example/p/4711', { platform: 'Misskey' }), MISSKEY_SERVER)).toBeNull();
      expect(directOpenLink(direct('Exact', 'https://misskey.example/web/statuses/112233', { platform: 'Misskey' }), MISSKEY_SERVER)).toBeNull();
    });

    it('never takes a Hacker News address for a Slack, Telegram, Mastodon or mail note', () => {
      expect(directOpenLink(direct('Exact', HACKER_NEWS, { platform: 'Slack' }))).toBeNull();
      expect(directOpenLink(direct('Exact', HACKER_NEWS, { platform: 'Telegram' }))).toBeNull();
      expect(directOpenLink(direct('Exact', HACKER_NEWS, { platform: 'Mastodon' }), INSTANCE)).toBeNull();
      expect(directOpenLink(direct('Exact', HACKER_NEWS, { platform: 'Mail' }))).toBeNull();
    });

    it('never takes a Mastodon address for a Slack, Telegram or mail note, nor a chat address for a Mastodon note', () => {
      expect(directOpenLink(direct('Exact', MASTODON, { platform: 'Slack' }), INSTANCE)).toBeNull();
      expect(directOpenLink(direct('Exact', MASTODON, { platform: 'Telegram' }), INSTANCE)).toBeNull();
      expect(directOpenLink(direct('Exact', MASTODON, { platform: 'Mail' }), INSTANCE)).toBeNull();
      expect(directOpenLink(direct('Exact', SLACK, { platform: 'Mastodon' }), INSTANCE)).toBeNull();
      expect(directOpenLink(direct('Exact', TELEGRAM, { platform: 'Mastodon' }), INSTANCE)).toBeNull();
    });

    it('gives no link without a link kind, however valid the address is', () => {
      expect(directOpenLink(note({ platform: 'Slack', openUrl: SLACK }))).toBeNull();
      expect(directOpenLink(note({ platform: 'Slack', openUrl: SLACK, openLinkKind: null, openVia: null }))).toBeNull();
    });

    it('never takes the address of one chat platform for the other, nor an exact link for a mail', () => {
      expect(directOpenLink(direct('Exact', TELEGRAM, { platform: 'Slack' }))).toBeNull();
      expect(directOpenLink(direct('Exact', SLACK, { platform: 'Telegram' }))).toBeNull();
      expect(directOpenLink(direct('Exact', SLACK, { platform: 'Mail' }))).toBeNull();
    });

    it.each([
      [GMAIL_SEARCH, 'Search'],
      [GMAIL_START, 'Mailbox'],
      [GMX, 'Mailbox'],
      ['https://www.gmx.ch/mail/', 'Mailbox'],
      ['https://web.de/email/', 'Mailbox'],
      ['https://www.icloud.com/mail', 'Mailbox'],
      ['https://office.hostpoint.ch/', 'Mailbox'],
    ] as const)('accepts the mail link %s of kind %s', (address, kind) => {
      expect(directOpenLink(direct(kind, address))).toBe(new URL(address).href);
    });

    it.each([
      ['https://evil.example/mail/', 'Mailbox'],
      ['https://www.gmx.net.evil.example/', 'Mailbox'],
      ['https://office.hostpoint.ch.evil.example/', 'Mailbox'],
      ['https://admin.hostpoint.ch/public/de/auth/cloud-office?redirect=1', 'Mailbox'],
      ['http://www.gmx.net/mail/', 'Mailbox'],
      ['https://user@www.gmx.net/mail/', 'Mailbox'],
      [GMX, 'Search'],
      [SLACK, 'Mailbox'],
      ['javascript:alert(1)', 'Search'],
    ] as const)('refuses the mail link %s of kind %s', (address, kind) => {
      expect(directOpenLink(direct(kind, address))).toBeNull();
    });

    it('refuses a search or mailbox link on a chat note', () => {
      expect(directOpenLink(direct('Mailbox', GMX, { platform: 'Slack' }))).toBeNull();
      expect(directOpenLink(direct('Search', GMAIL_SEARCH, { platform: 'Telegram' }))).toBeNull();
    });

    it('gives no direct link for an address the API left to the click', () => {
      expect(directOpenLink(note({ openUrl: GMX, openLinkKind: 'Mailbox', openVia: 'OnRequest' }))).toBeNull();
      expect(directOpenLink(note({ openUrl: null, openLinkKind: 'Mailbox', openVia: 'Direct' }))).toBeNull();
    });
  });

  describe('noteOpenAction', () => {
    it('is direct for a checked direct link and none for an unchecked one', () => {
      expect(noteOpenAction(direct('Exact', SLACK, { platform: 'Slack' }))).toBe('direct');
      expect(noteOpenAction(direct('Mailbox', GMX))).toBe('direct');
      expect(noteOpenAction(direct('Mailbox', 'https://evil.example/'))).toBe('none');
    });

    it('asks on request only for an exact link of a mail note the API marks so', () => {
      expect(noteOpenAction(note({ openLinkKind: 'Exact', openVia: 'OnRequest' }))).toBe('on-request');
      expect(noteOpenAction(note({ platform: 'LinkedIn', openLinkKind: 'Exact', openVia: 'OnRequest' }))).toBe('on-request');
      expect(noteOpenAction(note({ platform: 'Slack', openLinkKind: 'Exact', openVia: 'OnRequest' }))).toBe('none');
      expect(noteOpenAction(note({ chatContext: 'Reply', openLinkKind: 'Exact', openVia: 'OnRequest' }))).toBe('none');
      expect(noteOpenAction(note({ openLinkKind: 'Search', openVia: 'OnRequest' }))).toBe('none');
    });

    it('offers the setup only for an exact link of a mail note the API marks so', () => {
      expect(noteOpenAction(note({ openLinkKind: 'Exact', openVia: 'SetUp' }))).toBe('set-up');
      expect(noteOpenAction(note({ platform: 'Slack', openLinkKind: 'Exact', openVia: 'SetUp' }))).toBe('none');
      expect(noteOpenAction(note({ chatContext: 'Reply', openLinkKind: 'Exact', openVia: 'SetUp' }))).toBe('none');
      expect(noteOpenAction(note({ openLinkKind: 'Mailbox', openVia: 'SetUp' }))).toBe('none');
      expect(directOpenLink(note({ openLinkKind: 'Exact', openVia: 'SetUp', openUrl: OUTLOOK }))).toBeNull();
    });

    it('opens Outlook on the web at the inbox as a mailbox link, only on the two Outlook start hosts', () => {
      expect(directOpenLink(direct('Mailbox', 'https://outlook.live.com/mail/0/'))).toBe('https://outlook.live.com/mail/0/');
      expect(directOpenLink(direct('Mailbox', 'https://outlook.office.com/mail/'))).toBe('https://outlook.office.com/mail/');
      expect(directOpenLink(direct('Mailbox', 'https://outlook.live.com.evil.example/mail/'))).toBeNull();
      expect(directOpenLink(direct('Exact', 'https://outlook.live.com/mail/0/'))).toBeNull();
    });

    it('is none for a note without link kind', () => {
      expect(noteOpenAction(note({}))).toBe('none');
      expect(noteOpenAction(note({ openVia: 'OnRequest' }))).toBe('none');
    });
  });

  describe('hasOpenControl', () => {
    const GITHUB_ENTRY = 'https://github.com/notifications';
    const service = (extra: Partial<NoteListItem> = {}): NoteListItem =>
      note({ serviceKey: 'github', serviceName: 'GitHub', serviceAuthenticity: 'Verified', serviceEntryUrl: GITHUB_ENTRY, ...extra });

    it('is true for a note with a checked direct link or a link on request', () => {
      expect(hasOpenControl(direct('Mailbox', GMX), null)).toBe(true);
      expect(hasOpenControl(note({ openLinkKind: 'Exact', openVia: 'OnRequest' }), null)).toBe(true);
    });

    it('is true for a verified service mail with a checked entry page even without any mail link', () => {
      expect(hasOpenControl(service(), null)).toBe(true);
    });

    it('takes the instance host into account for the direct link', () => {
      const post = direct('Exact', MASTODON, { platform: 'Mastodon', chatContext: 'Mention' });

      expect(hasOpenControl(post, INSTANCE)).toBe(true);
      expect(hasOpenControl(post, null)).toBe(false);
    });

    it('is false for a note without a link, with an unchecked link or with a refused entry page', () => {
      expect(hasOpenControl(note({}), null)).toBe(false);
      expect(hasOpenControl(direct('Mailbox', 'https://evil.example/'), null)).toBe(false);
      expect(hasOpenControl(service({ serviceEntryUrl: 'https://evil.example/' }), null)).toBe(false);
      expect(hasOpenControl(service({ serviceAuthenticity: 'Failed' }), null)).toBe(false);
    });
  });

  describe('safeOutlookUrl', () => {
    it.each([OUTLOOK, 'https://outlook.office.com/owa/?ItemID=x', 'https://outlook.office365.com/owa/?ItemID=x'])('accepts the Outlook address %s', (value) => {
      expect(safeOutlookUrl(value)).toBe(new URL(value).href);
    });

    it.each([
      'https://outlook.live.com.evil.example/owa/?ItemID=x',
      'http://outlook.live.com/owa/?ItemID=x',
      'https://outlook.live.com/mail/?ItemID=x',
      'https://outlook.live.com/owa/',
      'https://outlook.live.com/owa/?',
      'https://outlook.live.com/owa/?ItemID=x#y',
      'https://user@outlook.live.com/owa/?ItemID=x',
      'https://outlook.live.com:8443/owa/?ItemID=x',
      'javascript:alert(1)',
      'not an address',
      'https://outlook.live.com@evil.com/owa/?x=1',
      'https://outlook.live.com\\@evil.com/owa/?x=1',
      'https://outlook.live.com./owa/?x=1',
      'https://outlook.live.com\\.evil.com/owa/?x=1',
    ])('refuses the Outlook address %s', (value) => {
      expect(safeOutlookUrl(value)).toBeNull();
    });
  });
});
