// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Sends one question to the assistant and gives back the events of the answer as they arrive. It uses fetch, because the answer is a
 * server-sent event stream that HttpClient cannot hand out piece by piece; so it sets the request guard header itself (the interceptor
 * covers HttpClient only) and sends the cookie of the same origin. The request is sent once and never repeated. A refusal before the
 * stream, a failed connection and a stream that breaks each end the sequence with one error event (the text of a body or of an
 * exception is never used); an abort ends it silently. An event that is still incomplete after ASSISTANT_STREAM_MAX_PENDING_CHARS
 * ends the sequence with the same error, so a stream that never ends an event cannot fill the memory.
 * @param message - The question of the owner, at most 2000 characters
 * @param signal - Aborts the request and the reading of the stream
 * @param context - The open action card this question may confirm (sent as confirmsPendingId) and the page language
 */
import { Injectable } from '@angular/core';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { ASSISTANT_STREAM_MAX_PENDING_CHARS } from '../../domain/constants/assistant.constants';
import {
  CONTENT_TYPE_HEADER_NAME,
  JSON_MEDIA_TYPE,
  REQUEST_GUARD_HEADER_NAME,
  REQUEST_GUARD_HEADER_VALUE,
  SAME_ORIGIN_CREDENTIALS,
} from '../../domain/constants/request-header.constants';
import { assistantErrorCodeOf } from '../../domain/helpers/assistant-error-code.helper';
import { parseSseText } from '../../domain/helpers/assistant-sse-parser.helper';
import { AssistantStreamEvent } from '../../domain/models/assistant/assistant-stream-event.type';
import { AssistantTurnContext } from '../../domain/models/assistant/assistant-turn-context.interface';

const UNREACHABLE: AssistantStreamEvent = { kind: 'error', code: 'Unreachable' };

const readJson = async (response: Response): Promise<unknown> => {
  try {
    return (await response.json()) as unknown;
  } catch {
    return null;
  }
};

@Injectable({ providedIn: 'root' })
export class DataAssistantStreamService {
  async *open(message: string, signal: AbortSignal, context: AssistantTurnContext): AsyncGenerator<AssistantStreamEvent> {
    let response: Response;
    try {
      response = await fetch(ApiRoutes.ASSISTANT_TURNS, {
        method: 'POST',
        credentials: SAME_ORIGIN_CREDENTIALS,
        headers: { [CONTENT_TYPE_HEADER_NAME]: JSON_MEDIA_TYPE, [REQUEST_GUARD_HEADER_NAME]: REQUEST_GUARD_HEADER_VALUE },
        body: JSON.stringify({
          message,
          confirmsPendingId: context.confirmsPendingId,
          language: context.language,
          setupHelp: context.setupHelp,
        }),
        signal,
      });
    } catch {
      if (!signal.aborted) yield UNREACHABLE;
      return;
    }
    if (!response.ok) {
      yield { kind: 'error', code: assistantErrorCodeOf(response.status, await readJson(response)) };
      return;
    }
    if (response.body === null) {
      yield UNREACHABLE;
      return;
    }
    yield* this.read(response.body, signal);
  }

  private async *read(body: ReadableStream<Uint8Array>, signal: AbortSignal): AsyncGenerator<AssistantStreamEvent> {
    const reader = body.getReader();
    const decoder = new TextDecoder();
    let pending = '';
    try {
      for (;;) {
        const chunk = await reader.read();
        if (chunk.done) {
          return;
        }
        const parsed = parseSseText(pending, decoder.decode(chunk.value, { stream: true }));
        pending = parsed.rest;
        yield* parsed.events;
        if (pending.length > ASSISTANT_STREAM_MAX_PENDING_CHARS) {
          yield UNREACHABLE;
          return;
        }
      }
    } catch {
      if (!signal.aborted) yield UNREACHABLE;
    } finally {
      reader.cancel().catch(() => undefined);
    }
  }
}
