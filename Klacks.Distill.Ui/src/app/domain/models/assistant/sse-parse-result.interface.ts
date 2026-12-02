// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The outcome of reading one piece of a stream: the complete events, and the incomplete text that belongs in front of the next piece.
 */
import { AssistantStreamEvent } from './assistant-stream-event.type';

export interface SseParseResult {
  readonly events: readonly AssistantStreamEvent[];
  readonly rest: string;
}
