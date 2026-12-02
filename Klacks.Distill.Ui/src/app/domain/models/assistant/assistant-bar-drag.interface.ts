// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AssistantBarOffset } from './assistant-bar-offset.interface';

export interface AssistantBarDrag {
  readonly pointerId: number;
  readonly startX: number;
  readonly startY: number;
  readonly origin: AssistantBarOffset;
}
