// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether a list row is a chat message: its platform is a chat platform, or the API gave it a chat context. For such
 * a row the sender address is a raw id of the platform (for Slack "U…") and is never shown, and the subject is the name of
 * the conversation, not a mail subject.
 * @param platform - The platform of the row
 * @param chatContext - The chat context of the row, null for mail
 */
import { CHAT_PLATFORMS } from '../constants/chat-platforms.constants';
import { ChatContext } from '../models/shared/chat-context.type';
import { MessagePlatform } from '../models/shared/message-platform.type';

export function isChatMessage(platform: MessagePlatform, chatContext: ChatContext | null): boolean {
  return chatContext !== null || CHAT_PLATFORMS.includes(platform);
}
