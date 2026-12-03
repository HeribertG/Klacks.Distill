// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The kind of source a note comes from when its account is not in the list: WhatsApp for a WhatsApp note, Signal for a Signal note, Mastodon for a Mastodon note, Hacker News for a Hacker News note, Discourse for a Discourse note, Misskey for a Misskey note, a chat source (drawn
 * like Slack) for any other chat note, otherwise a mailbox.
 * @param platform - The platform of the note
 * @param chatContext - The chat context of the note, null for mail
 */
import { DISCOURSE_PLATFORM, HACKER_NEWS_PLATFORM, MASTODON_PLATFORM, MISSKEY_PLATFORM, SIGNAL_PLATFORM, WHATSAPP_PLATFORM } from '../constants/chat-platforms.constants';
import { DISCOURSE_KIND, HACKER_NEWS_KIND, MAIL_KIND, MASTODON_KIND, MISSKEY_KIND, SIGNAL_KIND, SLACK_KIND, WHATSAPP_KIND } from '../constants/source-kinds.constants';
import { SourceKind } from '../models/mailboxes/source-kind.type';
import { ChatContext } from '../models/shared/chat-context.type';
import { MessagePlatform } from '../models/shared/message-platform.type';
import { isChatMessage } from './chat-message.helper';

export function noteSourceKind(platform: MessagePlatform, chatContext: ChatContext | null): SourceKind {
  if (platform === WHATSAPP_PLATFORM) return WHATSAPP_KIND;
  if (platform === SIGNAL_PLATFORM) return SIGNAL_KIND;
  if (platform === MASTODON_PLATFORM) return MASTODON_KIND;
  if (platform === HACKER_NEWS_PLATFORM) return HACKER_NEWS_KIND;
  if (platform === DISCOURSE_PLATFORM) return DISCOURSE_KIND;
  if (platform === MISSKEY_PLATFORM) return MISSKEY_KIND;
  return isChatMessage(platform, chatContext) ? SLACK_KIND : MAIL_KIND;
}
