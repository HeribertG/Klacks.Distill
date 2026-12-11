// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MessagePlatform } from '../shared/message-platform.type';

export interface BriefingPoint {
  readonly messageRefId: string;
  readonly createdUtc: string;
  readonly platform: MessagePlatform;
  readonly sourceAccountId: string;
  readonly accountName: string;
  readonly senderName: string;
  readonly text: string;
  readonly fromSentence: boolean;
  readonly importance: number;
  readonly deadline: string | null;
  readonly urgent: boolean;
}
