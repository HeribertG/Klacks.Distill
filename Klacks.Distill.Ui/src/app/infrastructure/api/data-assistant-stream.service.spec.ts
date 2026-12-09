// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { ASSISTANT_STREAM_MAX_PENDING_CHARS } from '../../domain/constants/assistant.constants';
import { AssistantStreamEvent } from '../../domain/models/assistant/assistant-stream-event.type';
import { DataAssistantStreamService } from './data-assistant-stream.service';

const encoder = new TextEncoder();
const NO_CARD = { confirmsPendingId: null, language: 'de', setupHelp: false } as const;
const NEWLINE = String.fromCharCode(10);

const streamOf = (chunks: readonly Uint8Array[]): ReadableStream<Uint8Array> =>
  new ReadableStream<Uint8Array>({
    start(controller) {
      chunks.forEach((chunk) => controller.enqueue(chunk));
      controller.close();
    },
  });

const okResponse = (chunks: readonly Uint8Array[]): Response =>
  new Response(streamOf(chunks), { status: 200, headers: { 'Content-Type': 'text/event-stream' } });

const collect = async (stream: AsyncGenerator<AssistantStreamEvent>): Promise<AssistantStreamEvent[]> => {
  const events: AssistantStreamEvent[] = [];
  for await (const event of stream) events.push(event);
  return events;
};

describe('DataAssistantStreamService', () => {
  let service: DataAssistantStreamService;
  let fetchMock: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fetchMock = vi.fn();
    vi.stubGlobal('fetch', fetchMock);
    service = TestBed.inject(DataAssistantStreamService);
  });

  afterEach(() => vi.unstubAllGlobals());

  it('posts the question once, with the guard header, the cookie of the same origin and the signal, and nothing else that identifies the owner', async () => {
    fetchMock.mockResolvedValue(okResponse([encoder.encode('event: done\ndata: {}\n\n')]));
    const controller = new AbortController();

    await collect(service.open('Which notes are open?', controller.signal, NO_CARD));

    expect(fetchMock).toHaveBeenCalledTimes(1);
    const [url, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(url).toBe('/api/assistant/turns');
    expect(init.method).toBe('POST');
    expect(init.credentials).toBe('same-origin');
    expect(init.signal).toBe(controller.signal);
    expect(init.headers).toEqual({ 'Content-Type': 'application/json', 'X-Distill-Request': '1' });
    expect(JSON.parse(init.body as string)).toEqual({ message: 'Which notes are open?', confirmsPendingId: null, language: 'de', setupHelp: false });
  });

  it('sends the id of the open action card and the page language with the question', async () => {
    fetchMock.mockResolvedValue(okResponse([encoder.encode('event: done' + NEWLINE + 'data: {}' + NEWLINE + NEWLINE)]));

    await collect(service.open('ja', new AbortController().signal, { confirmsPendingId: 'card-1', language: 'fr', setupHelp: false }));

    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(JSON.parse(init.body as string)).toEqual({ message: 'ja', confirmsPendingId: 'card-1', language: 'fr', setupHelp: false });
  });

  it('marks the turn the guide sends where a setup playbook ends as setup help', async () => {
    fetchMock.mockResolvedValue(okResponse([encoder.encode('event: done' + NEWLINE + 'data: {}' + NEWLINE + NEWLINE)]));

    await collect(service.open('Help me.', new AbortController().signal, { confirmsPendingId: null, language: 'it', setupHelp: true }));

    const [, init] = fetchMock.mock.calls[0] as [string, RequestInit];
    expect(JSON.parse(init.body as string)).toEqual({ message: 'Help me.', confirmsPendingId: null, language: 'it', setupHelp: true });
  });

  it('reads the events from pieces that split an event, a line and a multi-byte character', async () => {
    const bytes = encoder.encode(
      'event: stream_start\ndata: {}\n\nevent: content\ndata: {"text":"Grüße ä€"}\n\nevent: done\ndata: {}\n\n',
    );
    const pieces: Uint8Array[] = [];
    for (let at = 0; at < bytes.length; at += 3) pieces.push(bytes.slice(at, at + 3));
    fetchMock.mockResolvedValue(okResponse(pieces));

    const events = await collect(service.open('hi', new AbortController().signal, NO_CARD));

    expect(events).toEqual([{ kind: 'start' }, { kind: 'content', text: 'Grüße ä€' }, { kind: 'done' }]);
  });

  it.each([
    [409, { code: 'TurnRunning' }, 'TurnRunning'],
    [424, { code: 'NoModel' }, 'NoModel'],
    [400, { code: 'InvalidRequest' }, 'InvalidRequest'],
    [401, null, 'SessionEnded'],
    [403, null, 'Internal'],
    [413, null, 'InvalidRequest'],
    [500, { code: 'Internal' }, 'Internal'],
  ])('turns the answer %i before the stream into the error code %s and sends no second request', async (status, body, code) => {
    fetchMock.mockResolvedValue(new Response(body === null ? null : JSON.stringify(body), { status }));

    const events = await collect(service.open('hi', new AbortController().signal, NO_CARD));

    expect(events).toEqual([{ kind: 'error', code }]);
    expect(fetchMock).toHaveBeenCalledTimes(1);
  });

  it('says Unreachable when there is no answer at all, and never uses the text of the failure', async () => {
    fetchMock.mockRejectedValue(new TypeError('Failed to fetch https://secret.example'));

    const events = await collect(service.open('hi', new AbortController().signal, NO_CARD));

    expect(events).toEqual([{ kind: 'error', code: 'Unreachable' }]);
  });

  it('ends silently when the request is aborted before an answer', async () => {
    const controller = new AbortController();
    fetchMock.mockImplementation(() => {
      controller.abort();
      return Promise.reject(new DOMException('aborted', 'AbortError'));
    });

    expect(await collect(service.open('hi', controller.signal, NO_CARD))).toEqual([]);
  });

  it('ends silently when the stream is aborted while it is read, and keeps what came before', async () => {
    const controller = new AbortController();
    const body = new ReadableStream<Uint8Array>({
      start(stream) {
        stream.enqueue(encoder.encode('event: content\ndata: {"text":"a"}\n\n'));
      },
      pull() {
        controller.abort();
        return Promise.reject(new DOMException('aborted', 'AbortError'));
      },
    });
    fetchMock.mockResolvedValue(new Response(body, { status: 200 }));

    expect(await collect(service.open('hi', controller.signal, NO_CARD))).toEqual([{ kind: 'content', text: 'a' }]);
  });

  it('says Unreachable when the stream breaks without an abort', async () => {
    const body = new ReadableStream<Uint8Array>({
      pull() {
        return Promise.reject(new TypeError('network error'));
      },
    });
    fetchMock.mockResolvedValue(new Response(body, { status: 200 }));

    expect(await collect(service.open('hi', new AbortController().signal, NO_CARD))).toEqual([{ kind: 'error', code: 'Unreachable' }]);
  });

  it('keeps the events that came before and says Unreachable when one event never ends and grows past the limit', async () => {
    const cancelled = vi.fn();
    const piece = encoder.encode('x'.repeat(64 * 1024));
    let sent = 0;
    const body = new ReadableStream<Uint8Array>({
      start(stream) {
        stream.enqueue(encoder.encode(['event: content', 'data: {"text":"a"}', '', 'event: content', 'data: '].join(NEWLINE)));
      },
      pull(stream) {
        sent += 1;
        stream.enqueue(piece);
      },
      cancel: cancelled,
    });
    fetchMock.mockResolvedValue(new Response(body, { status: 200 }));

    const events = await collect(service.open('hi', new AbortController().signal, NO_CARD));

    expect(events).toEqual([{ kind: 'content', text: 'a' }, { kind: 'error', code: 'Unreachable' }]);
    expect(sent * piece.length).toBeLessThanOrEqual(ASSISTANT_STREAM_MAX_PENDING_CHARS + 2 * piece.length);
    expect(cancelled).toHaveBeenCalled();
  });
});
