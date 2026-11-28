// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChatContext } from '../../../domain/models/shared/chat-context.type';

export const CHAT_CONTEXT_KEYS: Readonly<Record<ChatContext, string>> = {
  DirectMessage: 'chat-context.direct-message',
  GroupMessage: 'chat-context.group-message',
  ThreadReply: 'chat-context.thread-reply',
  Mention: 'chat-context.mention',
  Reply: 'chat-context.reply',
};
