// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A card of an assistant action in the transcript. Values come from the fixed value domain of the kind; topics are read by Distill.
 * @param pendingId - The id of the waiting proposal (confirm, cancel), else null
 * @param logId - The id of the audit entry (undo), else null
 * @param value - The value after the action, else null
 * @param before - The value before the action, else null
 * @param canUndo - The undo icon is offered
 */
import { AssistantActionCardState } from './assistant-action-card-state.type';
import { AssistantActionKind } from './assistant-action-kind.type';
import { AssistantActionNote } from './assistant-action-note.interface';

export interface AssistantActionCard {
  readonly pendingId: string | null;
  readonly logId: string | null;
  readonly kind: AssistantActionKind;
  readonly state: AssistantActionCardState;
  readonly count: number;
  readonly notes: readonly AssistantActionNote[];
  readonly value: string | null;
  readonly before: string | null;
  readonly canUndo: boolean;
}
