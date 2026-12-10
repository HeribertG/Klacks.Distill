// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ChatContext } from '../shared/chat-context.type';
import { MessagePlatform } from '../shared/message-platform.type';
import { GistKind } from './gist-kind.type';
import { NoteKind } from './note-kind.type';
import { NoteNotice } from './note-notice.type';
import { NoteOpenLinkKind } from './note-open-link-kind.type';
import { NoteOpenVia } from './note-open-via.type';
import { NoteStateReason } from './note-state-reason.type';
import { NoteState } from './note-state.type';
import { ServiceAuthenticity } from './service-authenticity.type';
import { SourceReadState } from './source-read-state.type';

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
  readonly openLinkKind?: NoteOpenLinkKind | null;
  readonly openVia?: NoteOpenVia | null;
  readonly senderIsBot?: boolean;
  readonly serviceKey?: string | null;
  readonly serviceName?: string | null;
  readonly serviceEntryUrl?: string | null;
  readonly serviceAuthenticity?: ServiceAuthenticity | null;
  readonly fromMailbox?: boolean;
  readonly knownServiceDomain?: boolean;
  readonly state: NoteState;
  readonly stateReason: NoteStateReason | null;
  readonly doneUtc: string | null;
  readonly keptOpenUtc: string | null;
  readonly sourceReadState: SourceReadState;
  readonly sourceReadUtc: string | null;
  readonly notice: NoteNotice;
}
