// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Checks of the add-mailbox form before anything is sent, as i18n keys (null = fine), and the values that are sent. The
 * address must look like a plain mail address (the API checks it again); the server needs a plain host name (letters a-z,
 * digits, hyphens and dots only; see isPlainHostName), a user name and a port between 1 and 65535. Host and user name are
 * sent trimmed, nothing else is changed. portAfterEncryptionChange moves the port with a switch of the encryption choice
 * (993 for encryption from the start, 143 for STARTTLS) unless the reader typed the port himself.
 * @param address - The mail address as typed
 * @param draft - The server details as typed
 * @param displayName - The name typed for the mailbox; empty = the address
 * @param port - The port as it stands before the switch
 * @param portTyped - True when the reader typed the port himself
 * @param useSsl - The new choice: true = encrypted from the start, false = STARTTLS
 */
import { MailboxLimits } from '../constants/mailbox-limits.constants';
import { MailboxServerDraft } from '../models/mailboxes/mailbox-server-draft.interface';
import { MailboxServer } from '../models/mailboxes/mailbox-server.interface';
import { isPlainHostName } from './mail-host.helper';

const PLAIN_ADDRESS = /^[^\s@]+@[^\s@.]+(?:\.[^\s@.]+)+$/u;
const INVISIBLE_CHARACTER = /[\p{Cc}\p{Cf}]/u;
const ADDRESS_INVALID_KEY = 'mailbox-add.error.address';
const SERVER_MISSING_KEY = 'mailbox-add.error.server-missing';
const HOST_INVALID_KEY = 'mailbox-add.error.host';
const USER_INVALID_KEY = 'mailbox-add.error.user';
const PORT_INVALID_KEY = 'mailbox-add.error.port';

export function addressErrorKey(address: string): string | null {
  const trimmed = address.trim();
  const plain = trimmed.length <= MailboxLimits.ADDRESS_MAX_LENGTH && PLAIN_ADDRESS.test(trimmed) && !INVISIBLE_CHARACTER.test(trimmed);
  return plain ? null : ADDRESS_INVALID_KEY;
}

export function serverDraftErrorKey(draft: MailboxServerDraft): string | null {
  const host = draft.host.trim();
  const userName = draft.userName.trim();
  if (host === '' || userName === '') return SERVER_MISSING_KEY;
  if (!isPlainHostName(host)) return HOST_INVALID_KEY;
  if (userName.length > MailboxLimits.NAME_MAX_LENGTH) return USER_INVALID_KEY;
  const port = draft.port;
  if (port === null || !Number.isInteger(port) || port < MailboxLimits.MIN_PORT || port > MailboxLimits.MAX_PORT) return PORT_INVALID_KEY;
  return null;
}

export function portAfterEncryptionChange(port: number | null, portTyped: boolean, useSsl: boolean): number | null {
  if (portTyped) return port;
  if (useSsl && port === MailboxLimits.STARTTLS_IMAP_PORT) return MailboxLimits.DEFAULT_IMAP_PORT;
  if (!useSsl && port === MailboxLimits.DEFAULT_IMAP_PORT) return MailboxLimits.STARTTLS_IMAP_PORT;
  return port;
}

export function toMailboxServer(draft: MailboxServerDraft): MailboxServer {
  return {
    host: draft.host.trim(),
    port: draft.port ?? MailboxLimits.DEFAULT_IMAP_PORT,
    useSsl: draft.useSsl,
    userName: draft.userName.trim(),
  };
}

export function mailboxDisplayName(displayName: string, address: string): string {
  return (displayName.trim() || address.trim()).slice(0, MailboxLimits.NAME_MAX_LENGTH);
}
