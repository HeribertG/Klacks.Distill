// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AssistantRole } from './assistant-role.type';

export interface AssistantHistoryItem {
  readonly id: string;
  readonly role: AssistantRole;
  readonly content: string;
  readonly createdUtc: string;
}
