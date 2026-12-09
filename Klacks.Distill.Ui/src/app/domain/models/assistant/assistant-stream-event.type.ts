// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One event of the stream of an assistant turn, as the client reads it: the turn was accepted (start), a piece of the answer
 * (content), a skill began or ended (function-call, function-result; the name of a catalogue skill only), the answer is stored
 * (done, with how many skill calls ran in the turn when the server reported a valid count), or the turn ended without an answer (error, with its code).
 * An action card was proposed (action-proposed) or an action ended (action-result; also an open card cancelled by this turn).
 * The assistant asked to open the add dialog of one source kind (navigate; only a kind of the fixed list is ever read) or the channel
 * setup guide (open-guide).
 */
import { SourceKind } from '../mailboxes/source-kind.type';
import { AssistantActionCard } from './assistant-action-card.interface';
import { AssistantErrorCode } from './assistant-error-code.type';

export type AssistantStreamEvent =
  | { readonly kind: 'start' }
  | { readonly kind: 'content'; readonly text: string }
  | { readonly kind: 'function-call'; readonly skill: string }
  | { readonly kind: 'function-result'; readonly skill: string; readonly success: boolean }
  | { readonly kind: 'done'; readonly skillsUsed?: number }
  | { readonly kind: 'error'; readonly code: AssistantErrorCode }
  | { readonly kind: 'action-proposed'; readonly card: AssistantActionCard }
  | { readonly kind: 'action-result'; readonly card: AssistantActionCard }
  | { readonly kind: 'navigate'; readonly sourceKind: SourceKind }
  | { readonly kind: 'open-guide' };
