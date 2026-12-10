// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { SenderBlockChannel } from './sender-block-channel.type';
import { SenderBlockScope } from './sender-block-scope.type';

export interface SenderBlockRule {
  readonly id: string;
  readonly channel: SenderBlockChannel;
  readonly scope: SenderBlockScope;
  readonly sender: string;
  readonly subjectPhrase: string | null;
  readonly hitCount: number;
  readonly lastHitUtc: string | null;
  readonly createdUtc: string;
}
