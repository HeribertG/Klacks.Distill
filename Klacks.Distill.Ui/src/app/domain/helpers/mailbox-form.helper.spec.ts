// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MailboxServerDraft } from '../models/mailboxes/mailbox-server-draft.interface';
import { addressErrorKey, mailboxDisplayName, portAfterEncryptionChange, serverDraftErrorKey, toMailboxServer } from './mailbox-form.helper';

const draft = (overrides: Partial<MailboxServerDraft> = {}): MailboxServerDraft => ({
  host: 'imap.example.org',
  port: 993,
  useSsl: true,
  userName: 'me@example.org',
  ...overrides,
});

describe('addressErrorKey', () => {
  it.each(['me@example.org', '  me@example.org  ', 'a.b+c@sub.example.co.uk', 'me@bücher.example'])('accepts %s', (address) => {
    expect(addressErrorKey(address)).toBeNull();
  });

  it.each(['', '   ', 'me', 'me@', '@example.org', 'me@example', 'me@@example.org', 'me@exa mple.org', 'a@b@c.org', `${'a'.repeat(190)}@example.org`])(
    'refuses %s',
    (address) => {
      expect(addressErrorKey(address)).toBe('mailbox-add.error.address');
    },
  );
});

describe('serverDraftErrorKey', () => {
  it('accepts a complete server', () => {
    expect(serverDraftErrorKey(draft())).toBeNull();
  });

  it.each([
    [{ host: '' }, 'mailbox-add.error.server-missing'],
    [{ host: '   ' }, 'mailbox-add.error.server-missing'],
    [{ userName: ' ' }, 'mailbox-add.error.server-missing'],
    [{ host: 'https://imap.example.org' }, 'mailbox-add.error.host'],
    [{ host: 'imap.example.org:993' }, 'mailbox-add.error.host'],
    [{ host: 'imap.example.org/x' }, 'mailbox-add.error.host'],
    [{ host: 'imap example.org' }, 'mailbox-add.error.host'],
    [{ host: `${'a'.repeat(256)}` }, 'mailbox-add.error.host'],
    [{ host: 'imap.example.org#evil' }, 'mailbox-add.error.host'],
    [{ host: 'imap.example.org?x=1' }, 'mailbox-add.error.host'],
    [{ host: 'imap%2eexample.org' }, 'mailbox-add.error.host'],
    [{ host: '[::1]' }, 'mailbox-add.error.host'],
    [{ host: 'imap.example.org]' }, 'mailbox-add.error.host'],
    [{ host: 'gооgle.com' }, 'mailbox-add.error.host'],
    [{ host: 'imap.bücher.example' }, 'mailbox-add.error.host'],
    [{ host: 'imap。example。org' }, 'mailbox-add.error.host'],
    [{ host: 'imap.example.org.' }, 'mailbox-add.error.host'],
    [{ host: 'imap..example.org' }, 'mailbox-add.error.host'],
    [{ host: 'a'.repeat(64) + '.org' }, 'mailbox-add.error.host'],
    [{ host: 'imap.example\u200B.org' }, 'mailbox-add.error.host'],
    [{ userName: 'u'.repeat(201) }, 'mailbox-add.error.user'],
    [{ port: null }, 'mailbox-add.error.port'],
    [{ port: 0 }, 'mailbox-add.error.port'],
    [{ port: 70000 }, 'mailbox-add.error.port'],
    [{ port: 99.5 }, 'mailbox-add.error.port'],
    [{ port: Number.NaN }, 'mailbox-add.error.port'],
  ])('refuses %o with %s', (overrides, key) => {
    expect(serverDraftErrorKey(draft(overrides))).toBe(key);
  });
});

describe('serverDraftErrorKey, hosts that are fine', () => {
  it.each(['imap.example.org', ' imap.example.org ', 'xn--ggle-55da.com', '192.168.1.5', 'localhost'])('accepts the host %j', (host) => {
    expect(serverDraftErrorKey(draft({ host }))).toBeNull();
  });
});

describe('portAfterEncryptionChange', () => {
  it('follows from 993 to 143 when the encryption is negotiated when connecting', () => {
    expect(portAfterEncryptionChange(993, false, false)).toBe(143);
  });

  it('follows from 143 to 993 when the encryption is on from the start', () => {
    expect(portAfterEncryptionChange(143, false, true)).toBe(993);
  });

  it.each([
    [993, true],
    [143, false],
    [587, true],
    [587, false],
    [2993, true],
  ])('keeps the port %i when it already fits or is none of the two usual ports (to implicit: %s)', (port, useSsl) => {
    expect(portAfterEncryptionChange(port, false, useSsl)).toBe(port);
  });

  it('never changes a port the reader typed himself, not even a usual one', () => {
    expect(portAfterEncryptionChange(993, true, false)).toBe(993);
    expect(portAfterEncryptionChange(143, true, true)).toBe(143);
  });

  it('leaves an empty port empty', () => {
    expect(portAfterEncryptionChange(null, false, false)).toBeNull();
    expect(portAfterEncryptionChange(null, false, true)).toBeNull();
  });
});

describe('toMailboxServer', () => {
  it('trims host and user name and keeps port and encryption', () => {
    expect(toMailboxServer(draft({ host: ' imap.example.org ', userName: ' me@example.org ', useSsl: false, port: 143 }))).toEqual({
      host: 'imap.example.org',
      port: 143,
      useSsl: false,
      userName: 'me@example.org',
    });
  });
});

describe('mailboxDisplayName', () => {
  it('takes the typed name, trimmed', () => {
    expect(mailboxDisplayName('  Privat ', 'me@example.org')).toBe('Privat');
  });

  it('takes the address when no name is typed', () => {
    expect(mailboxDisplayName('   ', ' me@example.org ')).toBe('me@example.org');
  });

  it('cuts a name to 200 characters', () => {
    expect(mailboxDisplayName('n'.repeat(250), 'me@example.org').length).toBe(200);
  });
});
