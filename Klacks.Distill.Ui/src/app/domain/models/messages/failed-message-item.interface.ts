// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChatContext } from '../shared/chat-context.type';
import { MessagePlatform } from '../shared/message-platform.type';

export interface FailedMessageItem {
  readonly messageRefId: string;
  readonly sourceAccountId: string;
  readonly sourceAccountName: string;
  readonly platform: MessagePlatform;
  readonly senderName: string;
  readonly senderAddress: string;
  readonly subject: string;
  readonly receivedUtc: string;
  readonly attempts: number;
  readonly externalId: string;
  readonly failureReason: string;
  readonly chatContext: ChatContext | null;
}
