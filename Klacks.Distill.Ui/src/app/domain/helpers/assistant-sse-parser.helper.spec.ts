// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { AssistantStreamEvent } from '../models/assistant/assistant-stream-event.type';
import { parseSseText } from './assistant-sse-parser.helper';

const frame = (name: string, data: string): string => `event: ${name}\ndata: ${data}\n\n`;

const readInPieces = (text: string, size: number): AssistantStreamEvent[] => {
  const events: AssistantStreamEvent[] = [];
  let pending = '';
  for (let at = 0; at < text.length; at += size) {
    const result = parseSseText(pending, text.slice(at, at + size));
    events.push(...result.events);
    pending = result.rest;
  }
  return events;
};

describe('parseSseText', () => {
  const whole =
    frame('stream_start', '{}') +
    frame('function_call', '{"skill":"list_notes"}') +
    frame('function_result', '{"skill":"list_notes","success":true}') +
    frame('content', '{"text":"Hallo Z\\u00fcrich \\u00e4 \\"quoted\\" <b>x</b>"}') +
    frame('done', '{}');
  const expected: AssistantStreamEvent[] = [
    { kind: 'start' },
    { kind: 'function-call', skill: 'list_notes' },
    { kind: 'function-result', skill: 'list_notes', success: true },
    { kind: 'content', text: 'Hallo Zürich ä "quoted" <b>x</b>' },
    { kind: 'done' },
  ];

  it('reads all event kinds of a whole stream', () => {
    expect(parseSseText('', whole)).toEqual({ events: expected, rest: '' });
  });

  it.each([1, 2, 3, 7, 13])('gives the same events when the stream arrives in pieces of %i characters', (size) => {
    expect(readInPieces(whole, size)).toEqual(expected);
  });

  it('reads the skill count of a done event and drops a count that is no whole number of at least 0', () => {
    const events = parseSseText(
      '',
      frame('done', '{"skillsUsed":0}') +
        frame('done', '{"skillsUsed":3}') +
        frame('done', '{"skillsUsed":-1}') +
        frame('done', '{"skillsUsed":1.5}') +
        frame('done', '{"skillsUsed":"0"}') +
        frame('done', '{"skillsUsed":null}'),
    ).events;

    expect(events).toEqual([
      { kind: 'done', skillsUsed: 0 },
      { kind: 'done', skillsUsed: 3 },
      { kind: 'done' },
      { kind: 'done' },
      { kind: 'done' },
      { kind: 'done' },
    ]);
  });

  it('keeps an incomplete event as the rest until the blank line arrives', () => {
    const first = parseSseText('', 'event: content\ndata: {"text":"ab"}\n');
    expect(first).toEqual({ events: [], rest: 'event: content\ndata: {"text":"ab"}\n' });

    expect(parseSseText(first.rest, '\n').events).toEqual([{ kind: 'content', text: 'ab' }]);
  });

  it('reads CRLF line breaks, also when the CR and the LF arrive in different pieces', () => {
    const text = 'event: content\r\ndata: {"text":"x"}\r\n\r\n';

    expect(parseSseText('', text).events).toEqual([{ kind: 'content', text: 'x' }]);
    for (let split = 1; split < text.length; split++) {
      const first = parseSseText('', text.slice(0, split));
      const second = parseSseText(first.rest, text.slice(split));
      expect([...first.events, ...second.events]).toEqual([{ kind: 'content', text: 'x' }]);
    }
  });

  it('skips malformed JSON, wrong shapes, unknown events, comments and events without data, and goes on with the next', () => {
    const text =
      frame('content', '{"text":') +
      frame('content', '{"text":5}') +
      frame('content', '"plain"') +
      frame('function_result', '{"skill":"a"}') +
      frame('unknown_event', '{}') +
      ': keep-alive\n\n' +
      'event: content\n\n' +
      'data: {"text":"no name"}\n\n' +
      frame('content', '{"text":"ok"}');

    expect(parseSseText('', text).events).toEqual([{ kind: 'content', text: 'ok' }]);
  });

  it('reads an action proposal as a waiting card and drops one without its id', () => {
    const proposal = '{"pendingId":"p-1","kind":"DailyTokenLimit","count":0,"notes":[],"value":"0","before":"40000","expiresUtc":"2026-12-03T10:00:00Z"}';
    const withoutId = '{"kind":"DailyTokenLimit","count":0,"notes":[]}';

    const { events } = parseSseText('', frame('action_proposed', proposal) + frame('action_proposed', withoutId));

    expect(events).toEqual([
      {
        kind: 'action-proposed',
        card: {
          pendingId: 'p-1',
          logId: null,
          kind: 'DailyTokenLimit',
          state: 'pending',
          count: 0,
          notes: [],
          value: '0',
          before: '40000',
          canUndo: false,
        },
      },
    ]);
  });

  it('reads an action result with the state of its outcome', () => {
    const result = '{"pendingId":"p-1","logId":"l-1","kind":"FetchNow","outcome":"AlreadyRunning","count":0,"notes":[],"canUndo":false}';

    const { events } = parseSseText('', frame('action_result', result));

    expect(events).toEqual([
      {
        kind: 'action-result',
        card: { pendingId: 'p-1', logId: 'l-1', kind: 'FetchNow', state: 'executed', count: 0, notes: [], value: null, before: null, canUndo: false },
      },
    ]);
  });

  it('reads an error event with an unknown code as Internal, and does not drop it', () => {
    expect(parseSseText('', frame('error', '{"code":"Nonsense"}')).events).toEqual([{ kind: 'error', code: 'Internal' }]);
    expect(parseSseText('', frame('error', '{}')).events).toEqual([{ kind: 'error', code: 'Internal' }]);
  });

  it('reads an error event with a known code and joins several data lines', () => {
    expect(parseSseText('', frame('error', '{"code":"BudgetUsedUp"}')).events).toEqual([{ kind: 'error', code: 'BudgetUsedUp' }]);
    expect(parseSseText('', 'event: content\ndata: {"text":\ndata: "two"}\n\n').events).toEqual([{ kind: 'content', text: 'two' }]);
  });

  it('reads a navigate event to the add dialog of a known kind', () => {
    expect(parseSseText('', frame('navigate', '{"target":"add_account","kind":"Telegram"}')).events).toEqual([
      { kind: 'navigate', sourceKind: 'Telegram' },
    ]);
    expect(parseSseText('', frame('navigate', '{"target":"add_account","kind":"HackerNews"}')).events).toEqual([
      { kind: 'navigate', sourceKind: 'HackerNews' },
    ]);
  });

  it('reads a navigate event to the channel setup guide', () => {
    expect(parseSseText('', frame('navigate', '{"target":"channel_setup"}')).events).toEqual([{ kind: 'open-guide' }]);
  });

  it.each(['{"target":"Channel_Setup"}', '{"target":"channel_setup "}', '{"target":"channel-setup"}'])(
    'ignores a navigate event whose target is not exactly the guide: %s',
    (data) => {
      expect(parseSseText('', frame('navigate', data) + frame('done', '{}')).events).toEqual([{ kind: 'done' }]);
    },
  );

  it.each([
    '{"target":"settings","kind":"Telegram"}',
    '{"target":"Add_Account","kind":"Telegram"}',
    '{"target":"add_account ","kind":"Telegram"}',
    '{"kind":"Telegram"}',
    '{"target":"add_account"}',
    '{"target":"add_account","kind":"Fax"}',
    '{"target":"add_account","kind":"telegram"}',
    '{"target":"add_account","kind":" Telegram"}',
    '{"target":"add_account","kind":3}',
    '{"target":"add_account","kind":["Telegram"]}',
    '{"target":"add_account","kind":"constructor"}',
    '{"target":"add_account","kind":"toString"}',
    '{"target":"add_account","kind":null}',
    '["add_account","Telegram"]',
  ])('ignores a navigate event that is not exactly the add dialog of a known kind: %s', (data) => {
    expect(parseSseText('', frame('navigate', data) + frame('done', '{}')).events).toEqual([{ kind: 'done' }]);
  });

  it('keeps the characters of a text exactly, line breaks included', () => {
    const data = JSON.stringify({ text: 'a\n\nb' });

    expect(parseSseText('', frame('content', data)).events).toEqual([{ kind: 'content', text: 'a\n\nb' }]);
  });
});
