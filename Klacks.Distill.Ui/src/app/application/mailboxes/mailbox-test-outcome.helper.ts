// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Turns a connection test answer, or the failure of the test request, into what the page shows. A kind this UI does not
 * know gets the general failure text and never counts as working. For a Slack account the answers that read differently in
 * Slack get Slack sentences: connected (without a mail count), a refused key, and a failure that can also mean a key of
 * another workspace. The Microsoft sentence for "SignInRequired" is never shown for Slack. A Telegram account gets its own
 * sentences for its five answers (connected without a count, failed, sign-in required, flood wait, unreachable); any other
 * known kind is the Telegram failure, and only "Connected" counts as working. An account of a kind this UI does not know gets
 * one neutral sentence, never a mail sentence, and never counts as working. A Hacker News account has three sentences (connected without a count,
 * Hacker News does not know the user name, failed); every other known kind is the Hacker News failure, and only "Connected" counts as working. A WhatsApp or Signal account has its own sentences (connected without a count, a new link needed, the helper program missing, refused, outdated or crashing, the network not reachable, a temporary ban, its keys used elsewhere, failed); every other known kind is its failure, and only "Connected" counts as working. A Discourse account has four sentences (connected without a count, the forum no longer accepts the key, the forum is slowing down requests, failed); every other known kind is the Discourse failure, and only "Connected" counts as working. A Misskey account has five sentences (connected without a count, the notifications work and the chat does not, the server no longer accepts the token, the server is slowing down requests, failed); every other known kind is the Misskey failure, only "Connected" counts as working, and "notifications work, chat does not" also counts as working (whatever the API flag says), because the token is valid and the notifications are read either way.
 * @param result - Answer of POST /api/source-accounts/{id}/test
 * @param kind - Kind of the tested account; mail when not given
 * @param key - i18n key of a failed test request
 */
import { DISCOURSE_KIND, HACKER_NEWS_KIND, MAIL_KIND, MASTODON_KIND, MISSKEY_KIND, SLACK_KIND, TELEGRAM_KIND } from '../../domain/constants/source-kinds.constants';
import { isLinkedDeviceKind } from '../../domain/helpers/linked-device-network.helper';
import { ConnectionTestResult } from '../../domain/models/mailboxes/connection-test-result.interface';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import {
  CONNECTED_WITHOUT_COUNT_KEY,
  CONNECTION_TEST_KEYS,
  DISCOURSE_CONNECTION_TEST_KEYS,
  DISCOURSE_TEST_FALLBACK_KEY,
  HACKER_NEWS_CONNECTION_TEST_KEYS,
  HACKER_NEWS_TEST_FALLBACK_KEY,
  LINKED_DEVICE_CONNECTION_TEST_KEYS,
  LINKED_DEVICE_TEST_FALLBACK_KEY,
  MASTODON_CONNECTION_TEST_KEYS,
  MASTODON_TEST_FALLBACK_KEY,
  MISSKEY_CONNECTION_TEST_KEYS,
  MISSKEY_TEST_FALLBACK_KEY,
  MISSKEY_CHAT_UNAVAILABLE_KIND,
  SLACK_CONNECTION_TEST_KEYS,
  TELEGRAM_CONNECTION_TEST_KEYS,
  TELEGRAM_TEST_FALLBACK_KEY,
  UNKNOWN_ACCOUNT_KIND_KEY,
  UNKNOWN_KIND_KEY,
} from './mailbox-text-keys.constants';
import { MailboxTestOutcome } from './mailbox-test-outcome.interface';

export function toOutcome(result: ConnectionTestResult, kind: SourceKind = MAIL_KIND): MailboxTestOutcome {
  if (!Object.hasOwn(CONNECTION_TEST_KEYS, result.kind)) {
    return failureOutcome(UNKNOWN_KIND_KEY);
  }
  if (kind === SLACK_KIND) {
    const slackKey = Object.hasOwn(SLACK_CONNECTION_TEST_KEYS, result.kind) ? SLACK_CONNECTION_TEST_KEYS[result.kind] : undefined;
    return { key: slackKey ?? CONNECTION_TEST_KEYS[result.kind], ok: result.ok, messageCount: result.messageCount };
  }
  if (kind === TELEGRAM_KIND) {
    const telegramKey = Object.hasOwn(TELEGRAM_CONNECTION_TEST_KEYS, result.kind) ? TELEGRAM_CONNECTION_TEST_KEYS[result.kind] : undefined;
    if (telegramKey === undefined) return failureOutcome(TELEGRAM_TEST_FALLBACK_KEY);
    return { key: telegramKey, ok: result.ok && result.kind === 'Connected', messageCount: null };
  }
  if (kind === MASTODON_KIND) {
    const mastodonKey = Object.hasOwn(MASTODON_CONNECTION_TEST_KEYS, result.kind) ? MASTODON_CONNECTION_TEST_KEYS[result.kind] : undefined;
    if (mastodonKey === undefined) return failureOutcome(MASTODON_TEST_FALLBACK_KEY);
    return { key: mastodonKey, ok: result.ok && result.kind === 'Connected', messageCount: null };
  }
  if (kind === HACKER_NEWS_KIND) {
    const hackerNewsKey = Object.hasOwn(HACKER_NEWS_CONNECTION_TEST_KEYS, result.kind) ? HACKER_NEWS_CONNECTION_TEST_KEYS[result.kind] : undefined;
    if (hackerNewsKey === undefined) return failureOutcome(HACKER_NEWS_TEST_FALLBACK_KEY);
    return { key: hackerNewsKey, ok: result.ok && result.kind === 'Connected', messageCount: null };
  }
  if (kind === DISCOURSE_KIND) {
    const discourseKey = Object.hasOwn(DISCOURSE_CONNECTION_TEST_KEYS, result.kind) ? DISCOURSE_CONNECTION_TEST_KEYS[result.kind] : undefined;
    if (discourseKey === undefined) return failureOutcome(DISCOURSE_TEST_FALLBACK_KEY);
    return { key: discourseKey, ok: result.ok && result.kind === 'Connected', messageCount: null };
  }
  if (kind === MISSKEY_KIND) {
    const misskeyKey = Object.hasOwn(MISSKEY_CONNECTION_TEST_KEYS, result.kind) ? MISSKEY_CONNECTION_TEST_KEYS[result.kind] : undefined;
    if (misskeyKey === undefined) return failureOutcome(MISSKEY_TEST_FALLBACK_KEY);
    const working = (result.ok && result.kind === 'Connected') || result.kind === MISSKEY_CHAT_UNAVAILABLE_KIND;
    return { key: misskeyKey, ok: working, messageCount: null };
  }
  if (isLinkedDeviceKind(kind)) {
    const linkedKey = Object.hasOwn(LINKED_DEVICE_CONNECTION_TEST_KEYS, result.kind) ? LINKED_DEVICE_CONNECTION_TEST_KEYS[result.kind] : undefined;
    if (linkedKey === undefined) return failureOutcome(LINKED_DEVICE_TEST_FALLBACK_KEY);
    return { key: linkedKey, ok: result.ok && result.kind === 'Connected', messageCount: null };
  }
  if (kind !== MAIL_KIND) {
    return failureOutcome(UNKNOWN_ACCOUNT_KIND_KEY);
  }
  const key = result.kind === 'Connected' && result.messageCount === null ? CONNECTED_WITHOUT_COUNT_KEY : CONNECTION_TEST_KEYS[result.kind];
  return { key, ok: result.ok, messageCount: result.messageCount };
}

export function failureOutcome(key: string): MailboxTestOutcome {
  return { key, ok: false, messageCount: null };
}
