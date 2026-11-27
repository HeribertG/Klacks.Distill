// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChatContext } from '../shared/chat-context.type';
import { MessagePlatform } from '../shared/message-platform.type';
import { GistKind } from './gist-kind.type';
import { NoteKind } from './note-kind.type';

export interface NoteListItem {
  readonly messageRefId: string;
  readonly sourceAccountId: string;
  readonly sourceAccountName: string;
  readonly platform: MessagePlatform;
  readonly senderName: string;
  readonly senderAddress: string;
  readonly subject: string;
  readonly receivedUtc: string;
  readonly topic: string;
  readonly gist: string;
  readonly expectedAction: string | null;
  readonly deadline: string | null;
  readonly importance: number;
  readonly kind: NoteKind;
  readonly reason: string;
  readonly gistKind: GistKind;
  readonly chatContext: ChatContext | null;
  readonly withoutAi: boolean;
  readonly openUrl: string | null;
  readonly senderIsBot?: boolean;
}
