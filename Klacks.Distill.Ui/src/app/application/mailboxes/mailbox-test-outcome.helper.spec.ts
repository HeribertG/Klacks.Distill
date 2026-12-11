// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ConnectionTestKind } from '../../domain/models/mailboxes/connection-test-kind.type';
import { ConnectionTestResult } from '../../domain/models/mailboxes/connection-test-result.interface';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { failureOutcome, toOutcome } from './mailbox-test-outcome.helper';

const answer = (kind: string, overrides: Partial<ConnectionTestResult> = {}): ConnectionTestResult => ({
  ok: false,
  kind: kind as ConnectionTestKind,
  messageCount: null,
  ...overrides,
});

describe('toOutcome', () => {
  it('turns a connected answer into the connected text with the number of mails', () => {
    expect(toOutcome(answer('Connected', { ok: true, messageCount: 42 }))).toEqual({
      key: 'connection-test.kind.connected',
      ok: true,
      messageCount: 42,
    });
  });

  it('uses the text without a number when a connected answer carries none', () => {
    expect(toOutcome(answer('Connected', { ok: true })).key).toBe('connection-test.kind.connected-no-count');
  });

  it.each([
    ['AuthenticationFailed', 'connection-test.kind.authentication-failed'],
    ['ServerUnreachable', 'connection-test.kind.server-unreachable'],
    ['TlsFailed', 'connection-test.kind.tls-failed'],
    ['FolderNotFound', 'connection-test.kind.folder-not-found'],
    ['Failed', 'connection-test.kind.failed'],
    ['SignInRequired', 'connection-test.kind.sign-in-required'],
    ['SignInNotConfigured', 'connection-test.kind.sign-in-not-configured'],
    ['SignInServiceUnreachable', 'connection-test.kind.sign-in-service-unreachable'],
    ['SignInAppRejected', 'connection-test.kind.sign-in-app-rejected'],
    ['HostNotAllowed', 'connection-test.kind.host-not-allowed'],
  ])('gives %s its own sentence and marks it as not working', (kind, key) => {
    expect(toOutcome(answer(kind))).toEqual({ key, ok: false, messageCount: null });
  });

  it.each(['SomethingNew', 'constructor', 'toString', ''])(
    'falls back to the general failure text for the unknown kind "%s" and never reports it as working',
    (kind) => {
      expect(toOutcome(answer(kind, { ok: true, messageCount: 3 }))).toEqual({
        key: 'connection-test.kind.failed',
        ok: false,
        messageCount: null,
      });
    },
  );
});

describe('failureOutcome', () => {
  it('shows the given text as a failed check without a number', () => {
    expect(failureOutcome('errors.unreachable')).toEqual({ key: 'errors.unreachable', ok: false, messageCount: null });
  });
});

describe('toOutcome for a Slack account', () => {
  it('says that Distill can read in Slack, without a number of mails', () => {
    expect(toOutcome(answer('Connected', { ok: true }), 'Slack')).toEqual({ key: 'connection-test.kind.slack-connected', ok: true, messageCount: null });
  });

  it.each([
    ['SignInRequired', 'connection-test.kind.slack-sign-in-required'],
    ['Failed', 'connection-test.kind.slack-failed'],
    ['SlackMissingScope', 'connection-test.kind.slack-missing-scope'],
    ['SlackRateLimited', 'connection-test.kind.slack-rate-limited'],
  ])('gives %s a Slack sentence and marks it as not working', (kind, key) => {
    expect(toOutcome(answer(kind), 'Slack')).toEqual({ key, ok: false, messageCount: null });
  });

  it.each(['SomethingNew', 'constructor', 'toString', '__proto__', ''])(
    'falls back to the general failure text for the unknown kind "%s", also for Slack',
    (kind) => {
      expect(toOutcome(answer(kind, { ok: true, messageCount: 1 }), 'Slack')).toEqual({ key: 'connection-test.kind.failed', ok: false, messageCount: null });
    },
  );

  it('takes the general sentence for a known kind that has no Slack sentence', () => {
    expect(toOutcome(answer('ServerUnreachable'), 'Slack').key).toBe('connection-test.kind.server-unreachable');
  });

  it('keeps the mail sentences when the kind is mail', () => {
    expect(toOutcome(answer('SignInRequired'), 'Imap').key).toBe('connection-test.kind.sign-in-required');
    expect(toOutcome(answer('Connected', { ok: true }), 'Imap').key).toBe('connection-test.kind.connected-no-count');
  });
});

describe('toOutcome for an account of a kind this UI does not know', () => {
  it.each(['Connected', 'AuthenticationFailed', 'SignInRequired', 'Failed', 'SlackMissingScope'])(
    'gives the answer %s the neutral sentence, never a mail sentence, and never reports it as working',
    (kind) => {
      expect(toOutcome(answer(kind, { ok: kind === 'Connected', messageCount: 3 }), 'Teams' as SourceKind)).toEqual({
        key: 'connection-test.kind.unknown-account',
        ok: false,
        messageCount: null,
      });
    },
  );
});

describe('toOutcome for a Telegram account', () => {
  it('says "connected" without a count', () => {
    expect(toOutcome(answer('Connected', { ok: true, messageCount: null }), 'Telegram')).toEqual({
      key: 'connection-test.kind.telegram-connected',
      ok: true,
      messageCount: null,
    });
  });

  it.each([
    ['Failed', 'connection-test.kind.telegram-failed'],
    ['SignInRequired', 'connection-test.kind.telegram-sign-in-required'],
    ['TelegramFloodWait', 'connection-test.kind.telegram-flood-wait'],
    ['TelegramUnreachable', 'connection-test.kind.telegram-unreachable'],
  ])('gives %s its Telegram sentence and never counts it as working', (kind, key) => {
    expect(toOutcome(answer(kind, { ok: false }), 'Telegram')).toEqual({ key, ok: false, messageCount: null });
  });

  it.each(['AuthenticationFailed', 'SlackMissingScope', 'FolderNotFound'])('gives the known kind %s the Telegram failure, never a mail sentence', (kind) => {
    expect(toOutcome(answer(kind, { ok: true, messageCount: 3 }), 'Telegram')).toEqual({
      key: 'connection-test.kind.telegram-failed',
      ok: false,
      messageCount: null,
    });
  });

  it('never reports a working test that is not "Connected"', () => {
    expect(toOutcome(answer('Failed', { ok: true }), 'Telegram').ok).toBe(false);
  });

  it.each(['SomethingNew', 'constructor', ''])('gives the unknown kind "%s" the neutral failure sentence, also for Telegram', (kind) => {
    expect(toOutcome(answer(kind, { ok: true, messageCount: 1 }), 'Telegram')).toEqual({ key: 'connection-test.kind.failed', ok: false, messageCount: null });
  });

});

describe('toOutcome for a Mastodon account', () => {
  it('says "connected" without a count', () => {
    expect(toOutcome(answer('Connected', { ok: true, messageCount: 3 }), 'Mastodon')).toEqual({ key: 'connection-test.kind.mastodon-connected', ok: true, messageCount: null });
  });

  it.each([
    ['Failed', 'connection-test.kind.mastodon-failed'],
    ['SignInRequired', 'connection-test.kind.mastodon-sign-in-required'],
    ['MastodonMissingScope', 'connection-test.kind.mastodon-missing-scope'],
    ['MastodonRateLimited', 'connection-test.kind.mastodon-rate-limited'],
  ])('gives %s its Mastodon sentence and never counts it as working', (kind, key) => {
    expect(toOutcome(answer(kind, { ok: false }), 'Mastodon')).toEqual({ key, ok: false, messageCount: null });
  });

  it.each(['AuthenticationFailed', 'SlackMissingScope', 'TelegramFloodWait'])('gives the known kind %s the Mastodon failure, never a mail sentence', (kind) => {
    expect(toOutcome(answer(kind, { ok: true, messageCount: 3 }), 'Mastodon')).toEqual({ key: 'connection-test.kind.mastodon-failed', ok: false, messageCount: null });
  });

  it('never reports a working test that is not "Connected"', () => {
    expect(toOutcome(answer('MastodonRateLimited', { ok: true }), 'Mastodon').ok).toBe(false);
  });
});

describe('toOutcome for a Hacker News account', () => {
  it('says "connected" without a count', () => {
    expect(toOutcome(answer('Connected', { ok: true, messageCount: 3 }), 'HackerNews')).toEqual({ key: 'connection-test.kind.hacker-news-connected', ok: true, messageCount: null });
  });

  it('says that Hacker News does not know the user name, and never counts it as working', () => {
    expect(toOutcome(answer('HackerNewsUserNotFound', { ok: false }), 'HackerNews')).toEqual({
      key: 'connection-test.kind.hacker-news-user-not-found',
      ok: false,
      messageCount: null,
    });
  });

  it.each(['Failed', 'SignInRequired', 'AuthenticationFailed', 'MastodonRateLimited', 'TelegramFloodWait'])('gives the kind %s the Hacker News failure, never a mail or key sentence', (kind) => {
    expect(toOutcome(answer(kind, { ok: true, messageCount: 3 }), 'HackerNews')).toEqual({ key: 'connection-test.kind.hacker-news-failed', ok: false, messageCount: null });
  });

  it('gives the new kind a text for every other kind of account too, as the general failure', () => {
    expect(toOutcome(answer('HackerNewsUserNotFound', { ok: false }), 'Mastodon').key).toBe('connection-test.kind.mastodon-failed');
    expect(toOutcome(answer('HackerNewsUserNotFound', { ok: false })).key).toBe('connection-test.kind.hacker-news-user-not-found');
  });
});

describe('toOutcome for a Discourse account', () => {
  it('says "connected" without a count', () => {
    expect(toOutcome(answer('Connected', { ok: true, messageCount: 3 }), 'Discourse')).toEqual({
      key: 'connection-test.kind.discourse-connected',
      ok: true,
      messageCount: null,
    });
  });

  it.each([
    ['SignInRequired', 'connection-test.kind.discourse-sign-in-required'],
    ['DiscourseRateLimited', 'connection-test.kind.discourse-rate-limited'],
    ['Failed', 'connection-test.kind.discourse-failed'],
  ])('gives %s its own sentence and never counts it as working', (kind, key) => {
    expect(toOutcome(answer(kind, { ok: true }), 'Discourse')).toEqual({ key, ok: false, messageCount: null });
  });

  it.each(['AuthenticationFailed', 'MastodonRateLimited', 'HackerNewsUserNotFound', 'TelegramFloodWait', 'MastodonMissingScope'])(
    'gives the kind %s the Discourse failure, never a mail or other key sentence',
    (kind) => {
      expect(toOutcome(answer(kind, { ok: true, messageCount: 3 }), 'Discourse')).toEqual({
        key: 'connection-test.kind.discourse-failed',
        ok: false,
        messageCount: null,
      });
    },
  );

  it('gives the new kind a text for every other kind of account too', () => {
    expect(toOutcome(answer('DiscourseRateLimited', { ok: false }), 'Mastodon').key).toBe('connection-test.kind.mastodon-failed');
    expect(toOutcome(answer('DiscourseRateLimited', { ok: false }), 'HackerNews').key).toBe('connection-test.kind.hacker-news-failed');
    expect(toOutcome(answer('DiscourseRateLimited', { ok: false })).key).toBe('connection-test.kind.discourse-rate-limited');
  });
});

describe('toOutcome for a Misskey account', () => {
  it('says "connected" without a count', () => {
    expect(toOutcome(answer('Connected', { ok: true, messageCount: 3 }), 'Misskey')).toEqual({
      key: 'connection-test.kind.misskey-connected',
      ok: true,
      messageCount: null,
    });
  });

  it('never counts "connected" as working when the API says it did not work', () => {
    expect(toOutcome(answer('Connected', { ok: false }), 'Misskey')).toEqual({
      key: 'connection-test.kind.misskey-connected',
      ok: false,
      messageCount: null,
    });
  });

  it('counts "notifications ok, chat not available" as working, whatever the API flag says, because the token is valid', () => {
    expect(toOutcome(answer('MisskeyChatUnavailable', { ok: false }), 'Misskey')).toEqual({
      key: 'connection-test.kind.misskey-chat-unavailable',
      ok: true,
      messageCount: null,
    });
  });

  it.each([
    ['SignInRequired', 'connection-test.kind.misskey-sign-in-required'],
    ['MisskeyRateLimited', 'connection-test.kind.misskey-rate-limited'],
    ['Failed', 'connection-test.kind.misskey-failed'],
  ])('gives %s its own sentence and never counts it as working', (kind, key) => {
    expect(toOutcome(answer(kind, { ok: true }), 'Misskey')).toEqual({ key, ok: false, messageCount: null });
  });

  it.each(['AuthenticationFailed', 'DiscourseRateLimited', 'MastodonMissingScope', 'TelegramFloodWait'])(
    'gives the kind %s the Misskey failure, never a mail or other key sentence',
    (kind) => {
      expect(toOutcome(answer(kind, { ok: true, messageCount: 3 }), 'Misskey')).toEqual({
        key: 'connection-test.kind.misskey-failed',
        ok: false,
        messageCount: null,
      });
    },
  );

  it('gives the new kinds a text for every other kind of account too, and never counts them as working there', () => {
    expect(toOutcome(answer('MisskeyChatUnavailable', { ok: true }), 'Discourse')).toEqual({
      key: 'connection-test.kind.discourse-failed',
      ok: false,
      messageCount: null,
    });
    expect(toOutcome(answer('MisskeyRateLimited', { ok: false }), 'Mastodon').key).toBe('connection-test.kind.mastodon-failed');
    expect(toOutcome(answer('MisskeyRateLimited', { ok: false })).key).toBe('connection-test.kind.misskey-rate-limited');
  });
});

describe('toOutcome for WhatsApp and Signal', () => {
  it.each([
    ['Connected', 'connection-test.kind.linked-device-connected'],
    ['HelperMissing', 'connection-test.kind.linked-device-helper-missing'],
    ['HelperRejected', 'connection-test.kind.linked-device-helper-rejected'],
    ['HelperOutdated', 'connection-test.kind.linked-device-helper-outdated'],
    ['HelperCrashing', 'connection-test.kind.linked-device-helper-crashing'],
    ['NetworkUnreachable', 'connection-test.kind.linked-device-network-unreachable'],
    ['NetworkTemporaryBan', 'connection-test.kind.linked-device-temporary-ban'],
    ['DeviceKeysInUse', 'connection-test.kind.linked-device-keys-in-use'],
  ])('turns the answer %s into its own text', (kind, key) => {
    const kinds: SourceKind[] = ['WhatsApp', 'Signal'];
    for (const sourceKind of kinds) {
      expect(toOutcome(answer(kind, { ok: kind === 'Connected' }), sourceKind).key).toBe(key);
    }
  });

  it('counts only a connected answer as fine and uses its own failure text for an answer of another kind of account', () => {
    expect(toOutcome(answer('Connected', { ok: true }), 'WhatsApp').ok).toBe(true);
    expect(toOutcome(answer('TlsFailed', { ok: true }), 'Signal')).toEqual({ key: 'connection-test.kind.linked-device-failed', ok: false, messageCount: null });
    expect(toOutcome(answer('SignInRequired'), 'WhatsApp').key).toBe('connection-test.kind.linked-device-sign-in-required');
  });
});
