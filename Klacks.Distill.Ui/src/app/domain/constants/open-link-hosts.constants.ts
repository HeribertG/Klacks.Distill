// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The exact hosts an open link of a note may point to: Outlook on the web for the address the API resolves on request, Gmail
 * for the search and mailbox links, and the webmail start pages of the API's table (docs/mailbox-providers.md). A host missing
 * here only hides the button; it never widens what the API sends.
 */
export const OUTLOOK_WEB_HOSTS: readonly string[] = ['outlook.live.com', 'outlook.office.com', 'outlook.office365.com'];
export const GMAIL_WEB_HOSTS: readonly string[] = ['mail.google.com'];
export const WEBMAIL_HOSTS: readonly string[] = ['www.gmx.net', 'www.gmx.ch', 'web.de', 'www.icloud.com', 'office.hostpoint.ch'];
export const MAILBOX_WEB_HOSTS: readonly string[] = [...GMAIL_WEB_HOSTS, ...WEBMAIL_HOSTS];
export const OUTLOOK_WEB_PATH = '/owa/';
