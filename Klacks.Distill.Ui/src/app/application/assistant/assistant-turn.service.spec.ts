// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { AssistantActionCard } from '../../domain/models/assistant/assistant-action-card.interface';
import { AssistantAnswerEvent } from '../../domain/models/assistant/assistant-answer-event.type';
import { AssistantHistoryItem } from '../../domain/models/assistant/assistant-history-item.interface';
import { AssistantStreamEvent } from '../../domain/models/assistant/assistant-stream-event.type';
import { DataAssistantStreamService } from '../../infrastructure/api/data-assistant-stream.service';
import { CLOCK } from '../polling/clock.token';
import { SessionExpiryService } from '../session/session-expiry.service';
import { AssistantTurnService } from './assistant-turn.service';

const HISTORY_URL = '/api/assistant/history';
const ACTIONS_URL = '/api/assistant/actions';
const PAUSE = String.fromCharCode(10).repeat(2);
const NOW_UTC = '2026-12-09T08:30:00.000Z';
const NOW_MS = Date.parse(NOW_UTC);

const proposedCard = (pendingId: string): AssistantActionCard => ({
  pendingId,
  logId: null,
  kind: 'DailyTokenLimit',
  state: 'pending',
  count: 0,
  notes: [],
  value: '0',
  before: '40000',
  canUndo: false,
});

const controlledStream = () => {
  const queue: (AssistantStreamEvent | null)[] = [];
  let wake: (() => void) | null = null;
  const state: { signal: AbortSignal | null } = { signal: null };
  const open = vi.fn(async function* (_message: string, signal: AbortSignal): AsyncGenerator<AssistantStreamEvent> {
    state.signal = signal;
    queue.length = 0;
    signal.addEventListener('abort', () => wake?.());
    for (;;) {
      while (queue.length === 0 && !signal.aborted) await new Promise<void>((resolve) => (wake = resolve));
      const next = queue.shift();
      if (signal.aborted || next === undefined || next === null) return;
      yield next;
    }
  });
  const push = async (...events: (AssistantStreamEvent | null)[]): Promise<void> => {
    queue.push(...events);
    wake?.();
    await new Promise((resolve) => setTimeout(resolve));
  };
  return { open, push, state };
};

describe('AssistantTurnService', () => {
  let service: AssistantTurnService;
  let http: HttpTestingController;
  let fake: ReturnType<typeof controlledStream>;
  let endSession: ReturnType<typeof vi.fn>;

  beforeEach(() => {
    fake = controlledStream();
    endSession = vi.fn();
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: DataAssistantStreamService, useValue: { open: fake.open } },
        { provide: SessionExpiryService, useValue: { end: endSession } },
        { provide: CLOCK, useValue: () => NOW_MS },
      ],
    });
    service = TestBed.inject(AssistantTurnService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  describe('a turn', () => {
    it('adds the question, opens the overlay, grows one answer from the content events and ends on done', async () => {
      const turn = service.send('  What is open?  ');
      await fake.push({ kind: 'start' });

      expect(service.running()).toBe(true);
      expect(service.overlayOpen()).toBe(true);
      expect(fake.open).toHaveBeenCalledWith('What is open?', expect.any(AbortSignal), {
        confirmsPendingId: null,
        language: expect.any(String),
        setupHelp: false,
      });

      await fake.push({ kind: 'content', text: 'Three ' }, { kind: 'content', text: 'notes.' });
      expect(service.messages().map((line) => [line.role, line.content])).toEqual([
        ['User', 'What is open?'],
        ['Assistant', 'Three notes.'],
      ]);

      await fake.push({ kind: 'done' }, null);
      await turn;
      expect(service.running()).toBe(false);
      expect(service.errorCode()).toBeNull();
    });

    it('marks an answer with a number but no skill call of its turn, and only that one', async () => {
      const first = service.send('How many notes?');
      await fake.push({ kind: 'content', text: 'You have 12 notes.' }, { kind: 'done', skillsUsed: 0 }, null);
      await first;
      const second = service.send('And now?');
      await fake.push({ kind: 'content', text: 'You have 12 notes.' }, { kind: 'done', skillsUsed: 1 }, null);
      await second;
      const third = service.send('Hello');
      await fake.push({ kind: 'content', text: 'Hello, how can I help?' }, { kind: 'done', skillsUsed: 0 }, null);
      await third;
      const fourth = service.send('How many?');
      await fake.push({ kind: 'content', text: 'You have 12 notes.' }, { kind: 'done' }, null);
      await fourth;

      expect(service.messages().filter((line) => line.role === 'Assistant').map((line) => line.withoutLookup === true)).toEqual([
        true,
        false,
        false,
        false,
      ]);
    });

    it('shows the skill that runs and forgets it when the skill ends and when the turn ends', async () => {
      const turn = service.send('How much budget is left?');
      await fake.push({ kind: 'function-call', skill: 'get_token_budget' });
      expect(service.currentSkill()).toBe('get_token_budget');

      await fake.push({ kind: 'function-result', skill: 'get_token_budget', success: true });
      expect(service.currentSkill()).toBeNull();

      await fake.push({ kind: 'function-call', skill: 'list_notes' }, { kind: 'done' }, null);
      await turn;
      expect(service.currentSkill()).toBeNull();
    });

    it('passes a navigate event on once as a navigation and adds no line to the history', async () => {
      const kinds: string[] = [];
      service.navigations.subscribe((kind) => kinds.push(kind));
      const turn = service.send('Connect Telegram');
      await fake.push({ kind: 'navigate', sourceKind: 'Telegram' }, { kind: 'content', text: 'Opened.' }, { kind: 'done' }, null);
      await turn;

      expect(kinds).toEqual(['Telegram']);
      expect(service.messages().map((line) => line.content)).toEqual(['Connect Telegram', 'Opened.']);
    });

    it('passes a navigate event to the guide on once as an opening of the guide and adds no line to the history', async () => {
      let openings = 0;
      service.guideOpenings.subscribe(() => (openings += 1));
      const turn = service.send('weiter');
      await fake.push({ kind: 'open-guide' }, { kind: 'content', text: 'The guide is open.' }, { kind: 'done' }, null);
      await turn;

      expect(openings).toBe(1);
      expect(service.messages().map((line) => line.content)).toEqual(['weiter', 'The guide is open.']);
    });

    it('keeps the error code of an error event and not any text', async () => {
      const turn = service.send('Hi');
      await fake.push({ kind: 'error', code: 'BudgetUsedUp' }, null);
      await turn;

      expect(service.errorCode()).toBe('BudgetUsedUp');
      expect(service.running()).toBe(false);
      expect(service.messages().map((line) => line.role)).toEqual(['User']);
    });

    it('says Unreachable when the stream ends without done or error, and clears the code of the last turn at the next question', async () => {
      const first = service.send('One');
      await fake.push({ kind: 'content', text: 'Part' }, null);
      await first;
      expect(service.errorCode()).toBe('Unreachable');

      const second = service.send('Two');
      expect(service.errorCode()).toBeNull();
      await fake.push({ kind: 'done' }, null);
      await second;
      expect(service.errorCode()).toBeNull();
    });

    it('stamps the question and the answer of this session with the time of this browser', async () => {
      const turn = service.send('Hi');
      await fake.push({ kind: 'content', text: 'A' }, { kind: 'done' });
      await turn;

      expect(service.messages().map((line) => line.createdUtc)).toEqual([NOW_UTC, NOW_UTC]);
    });

    it('stops reading after done and after an error, lets a later event change nothing and releases the stream', async () => {
      const turn = service.send('Hi');
      await fake.push({ kind: 'content', text: 'A' }, { kind: 'done' }, { kind: 'error', code: 'Internal' }, { kind: 'content', text: 'late' });
      await turn;

      expect(service.errorCode()).toBeNull();
      expect(service.messages().map((line) => line.content)).toEqual(['Hi', 'A']);
      expect(service.running()).toBe(false);

      const second = service.send('Again');
      await fake.push({ kind: 'error', code: 'BudgetUsedUp' }, { kind: 'done' }, { kind: 'content', text: 'late' });
      await second;

      expect(service.errorCode()).toBe('BudgetUsedUp');
      expect(service.messages().map((line) => line.content)).toEqual(['Hi', 'A', 'Again']);
    });

    it('refuses an empty question, one over 2000 characters and a second question while one runs', async () => {
      expect(await service.send('   ')).toBe(false);
      expect(await service.send('x'.repeat(2001))).toBe(false);
      expect(fake.open).not.toHaveBeenCalled();

      const turn = service.send('Running');
      expect(await service.send('Another')).toBe(false);
      expect(fake.open).toHaveBeenCalledTimes(1);
      await fake.push({ kind: 'done' }, null);
      await turn;
    });

    it('ends the session in the UI when the stream says the session has ended, without another request', async () => {
      const turn = service.send('Hi');
      await fake.push({ kind: 'error', code: 'SessionEnded' }, null);
      await turn;

      expect(endSession).toHaveBeenCalledTimes(1);
      http.expectNone(HISTORY_URL);
      expect(service.errorCode()).toBe('SessionEnded');
    });
  });

  describe('stop', () => {
    it('aborts the request, ends running at once and leaves no error', async () => {
      const turn = service.send('Long question');
      await fake.push({ kind: 'content', text: 'Half' });

      service.stop();

      expect(fake.state.signal?.aborted).toBe(true);
      expect(service.running()).toBe(false);
      expect(service.currentSkill()).toBeNull();
      await turn;
      expect(service.errorCode()).toBeNull();
      expect(service.messages().at(-1)?.content).toBe('Half');
    });

    it('does nothing when no turn runs and lets a new question go out afterwards', async () => {
      service.stop();
      expect(service.running()).toBe(false);

      const turn = service.send('Hi');
      service.stop();
      await turn;
      const next = service.send('Again');
      await fake.push({ kind: 'done' }, null);
      expect(await next).toBe(true);
      expect(fake.open).toHaveBeenCalledTimes(2);
    });
  });

  describe('answer events', () => {
    let events: AssistantAnswerEvent[];

    beforeEach(() => {
      events = [];
      service.answerEvents.subscribe((event) => events.push(event));
    });

    it('tells begin, each piece of text as shown and end for a turn that ended with done', async () => {
      const turn = service.send('Question');
      await fake.push({ kind: 'content', text: 'Three ' }, { kind: 'function-call', skill: 'list_notes' }, { kind: 'content', text: 'notes.' }, { kind: 'done' }, null);
      await turn;

      expect(events).toEqual([{ kind: 'begin' }, { kind: 'text', text: 'Three ' }, { kind: 'text', text: 'notes.' }, { kind: 'end' }]);
    });

    it('tells nothing for a question that is refused', async () => {
      await service.send('   ');

      expect(events).toEqual([]);
    });

    it('cancels on an error event, once', async () => {
      const turn = service.send('Hi');
      await fake.push({ kind: 'content', text: 'Part' }, { kind: 'error', code: 'Internal' }, null);
      await turn;

      expect(events).toEqual([{ kind: 'begin' }, { kind: 'text', text: 'Part' }, { kind: 'cancel' }]);
    });

    it('cancels when the stream ends without done', async () => {
      const turn = service.send('Hi');
      await fake.push({ kind: 'content', text: 'Part' }, null);
      await turn;

      expect(events.map((event) => event.kind)).toEqual(['begin', 'text', 'cancel']);
    });

    it('cancels at once on stop and on reset, and a later event of the old stream says nothing', async () => {
      const turn = service.send('Long');
      await fake.push({ kind: 'content', text: 'Half' });
      service.stop();
      await turn;
      expect(events.map((event) => event.kind)).toEqual(['begin', 'text', 'cancel']);

      const next = service.send('Again');
      await fake.push({ kind: 'content', text: 'New' });
      service.reset();
      await next;
      expect(events.map((event) => event.kind)).toEqual(['begin', 'text', 'cancel', 'begin', 'text', 'cancel']);
    });

    it('says nothing for the history', () => {
      service.loadHistory();
      http.expectOne({ method: 'GET', url: HISTORY_URL }).flush([{ id: 'a', role: 'Assistant', content: 'Old', createdUtc: '2026-12-02T08:00:01Z' }]);

      expect(events).toEqual([]);
    });
  });

  describe('history', () => {
    const items: AssistantHistoryItem[] = [
      { id: 'a', role: 'User', content: 'Hello', createdUtc: '2026-12-02T08:00:00Z' },
      { id: 'b', role: 'Assistant', content: '<b>Hi</b>', createdUtc: '2026-12-02T08:00:01Z' },
    ];

    it('loads the thread as plain lines', () => {
      service.loadHistory();
      http.expectOne({ method: 'GET', url: HISTORY_URL }).flush(items);

      expect(service.messages()).toEqual([
        { key: 'a', role: 'User', content: 'Hello', createdUtc: '2026-12-02T08:00:00Z' },
        { key: 'b', role: 'Assistant', content: '<b>Hi</b>', createdUtc: '2026-12-02T08:00:01Z' },
      ]);
    });

    it('does not replace lines of this session with a late history answer', async () => {
      service.loadHistory();
      const turn = service.send('New');
      await fake.push({ kind: 'done' }, null);
      await turn;

      http.expectOne({ method: 'GET', url: HISTORY_URL }).flush(items);

      expect(service.messages().map((line) => line.content)).toEqual(['New']);
    });

    it('deletes the thread with DELETE and empties the lines', () => {
      service.loadHistory();
      http.expectOne(HISTORY_URL).flush(items);

      service.clearHistory();
      expect(service.clearing()).toBe(true);
      http.expectOne({ method: 'DELETE', url: HISTORY_URL }).flush(null, { status: 204, statusText: 'No Content' });

      expect(service.messages()).toEqual([]);
      expect(service.clearing()).toBe(false);
    });

    it('keeps the lines and names the failure when the deletion fails', () => {
      service.loadHistory();
      http.expectOne(HISTORY_URL).flush(items);

      service.clearHistory();
      http.expectOne({ method: 'DELETE', url: HISTORY_URL }).flush(null, { status: 500, statusText: 'Server Error' });

      expect(service.messages().length).toBe(2);
      expect(service.errorCode()).toBe('Internal');
      expect(service.clearing()).toBe(false);
    });

    it('does not delete while a turn runs', async () => {
      const turn = service.send('Running');

      service.clearHistory();

      http.expectNone(HISTORY_URL);
      await fake.push({ kind: 'done' }, null);
      await turn;
    });
  });

  it('reset cancels a history read that is still pending, so a late answer writes nothing back', () => {
    service.loadHistory();
    const read = http.expectOne({ method: 'GET', url: HISTORY_URL });

    service.reset();

    expect(read.cancelled).toBe(true);
    expect(service.messages()).toEqual([]);
    service.loadHistory();
    http.expectOne({ method: 'GET', url: HISTORY_URL }).flush([{ id: 'a', role: 'User', content: 'Fresh', createdUtc: '2026-12-02T08:00:00Z' }]);
    expect(service.messages().map((line) => line.content)).toEqual(['Fresh']);
  });

  it('reset cancels a deletion that is still pending', () => {
    service.clearHistory();
    const deletion = http.expectOne({ method: 'DELETE', url: HISTORY_URL });

    service.reset();

    expect(deletion.cancelled).toBe(true);
    expect(service.clearing()).toBe(false);
  });

  it('reset stops the turn and forgets everything of the session', async () => {
    const turn = service.send('Hi');
    await fake.push({ kind: 'content', text: 'A' });

    service.reset();
    await turn;

    expect(service.running()).toBe(false);
    expect(service.messages()).toEqual([]);
    expect(service.overlayOpen()).toBe(false);
    expect(fake.state.signal?.aborted).toBe(true);
  });

  describe('actions', () => {
    const cards = () => service.messages().flatMap((line) => (line.action === undefined ? [] : [{ key: line.key, card: line.action }]));

    const propose = async (pendingId: string): Promise<void> => {
      const turn = service.send('KI aus');
      await fake.push({ kind: 'start' }, { kind: 'content', text: 'Gern.' }, { kind: 'action-proposed', card: proposedCard(pendingId) });
      await fake.push({ kind: 'done' });
      await turn;
    };

    it('shows a proposal as a waiting card, speaks its question before the end, and the next question carries its id', async () => {
      const heard: AssistantAnswerEvent[] = [];
      service.answerEvents.subscribe((event) => heard.push(event));

      await propose('p-1');

      expect(cards()).toEqual([{ key: expect.any(String), card: proposedCard('p-1') }]);
      expect(heard.map((event) => event.kind)).toEqual(['begin', 'text', 'text', 'end']);
      expect(heard[2]).toEqual({ kind: 'text', text: PAUSE + 'assistant.action.question' });
      const next = service.send('ja');
      await fake.push({ kind: 'done' });
      await next;
      expect(fake.open).toHaveBeenLastCalledWith('ja', expect.any(AbortSignal), {
        confirmsPendingId: 'p-1',
        language: expect.any(String),
        setupHelp: false,
      });
    });

    it('asks for setup help with the fixed sentence, marked as setup help and without the id of the open card', async () => {
      await propose('p-1');

      const asked = service.askSetupHelp();
      await fake.push({ kind: 'done' });

      expect(await asked).toBe(true);
      expect(fake.open).toHaveBeenLastCalledWith('setup-playbook.fallback.ask', expect.any(AbortSignal), {
        confirmsPendingId: null,
        language: expect.any(String),
        setupHelp: true,
      });
      expect(service.messages().some((line) => line.role === 'User' && line.content === 'setup-playbook.fallback.ask')).toBe(true);
    });

    it('does not ask for setup help while a turn runs', async () => {
      const turn = service.send('What is open?');
      await fake.push({ kind: 'start' });

      expect(await service.askSetupHelp()).toBe(false);
      expect(fake.open).toHaveBeenCalledTimes(1);

      await fake.push({ kind: 'done' });
      await turn;
    });

    it('updates the card with the same id from a result, adds a card for a direct action, and a newer proposal replaces the open one', async () => {
      await propose('p-1');
      await propose('p-2');
      const turn = service.send('weiter');
      await fake.push(
        { kind: 'action-result', card: { ...proposedCard('p-2'), state: 'cancelled', value: null, before: null } },
        { kind: 'action-result', card: { ...proposedCard('x'), pendingId: null, logId: 'l-1', kind: 'FetchNow', state: 'executed' } },
        { kind: 'done' },
      );
      await turn;

      expect(cards().map((entry) => entry.card.state)).toEqual(['replaced', 'cancelled', 'executed']);
      expect(cards()[1].card.value).toBe('0');
    });

    it('confirms a card with POST and shows how it ended; a card that is no longer open shows expired', async () => {
      await propose('p-1');
      service.confirmCard(cards()[0].key);
      http
        .expectOne({ method: 'POST', url: `${ACTIONS_URL}/p-1/confirm` })
        .flush({ logId: 'l-1', kind: 'DailyTokenLimit', outcome: 'Executed', count: 0, value: '0', before: '40000', canUndo: true, notes: [] });
      expect(cards()[0].card).toEqual({ ...proposedCard('p-1'), logId: 'l-1', state: 'executed', canUndo: true });

      await propose('p-2');
      service.confirmCard(cards()[1].key);
      http.expectOne(`${ACTIONS_URL}/p-2/confirm`).flush({ code: 'ActionNotOpen' }, { status: 404, statusText: 'Not Found' });
      expect(cards()[1].card.state).toBe('expired');
      expect(service.actionBusy()).toBe(false);
    });

    it('cancels a card with DELETE and shows it cancelled at once', async () => {
      await propose('p-1');

      service.cancelCard(cards()[0].key);

      expect(cards()[0].card.state).toBe('cancelled');
      http.expectOne({ method: 'DELETE', url: `${ACTIONS_URL}/p-1` }).flush(null, { status: 204, statusText: 'No Content' });
    });

    it('undoes an executed action, and a value changed meanwhile ends the undo offer with its own state', async () => {
      await propose('p-1');
      service.confirmCard(cards()[0].key);
      http
        .expectOne(`${ACTIONS_URL}/p-1/confirm`)
        .flush({ logId: 'l-1', kind: 'DailyTokenLimit', outcome: 'Executed', count: 0, value: '0', before: '40000', canUndo: true, notes: [] });

      service.undoCard(cards()[0].key);
      http.expectOne({ method: 'POST', url: `${ACTIONS_URL}/log/l-1/undo` }).flush({ code: 'ChangedMeanwhile' }, { status: 409, statusText: 'Conflict' });

      expect(cards()[0].card.state).toBe('changed-meanwhile');
      expect(cards()[0].card.canUndo).toBe(false);
    });

    it('keeps the undo offer after a network failure or a failed undo and shows the failure; not undoable ends the offer', async () => {
      await propose('p-1');
      service.confirmCard(cards()[0].key);
      http
        .expectOne(`${ACTIONS_URL}/p-1/confirm`)
        .flush({ logId: 'l-1', kind: 'DailyTokenLimit', outcome: 'Executed', count: 0, value: '0', before: '40000', canUndo: true, notes: [] });

      service.undoCard(cards()[0].key);
      http.expectOne(`${ACTIONS_URL}/log/l-1/undo`).error(new ProgressEvent('error'));
      expect(cards()[0].card).toEqual(expect.objectContaining({ state: 'executed', canUndo: true }));
      expect(service.errorCode()).toBe('Unreachable');

      service.undoCard(cards()[0].key);
      http.expectOne(`${ACTIONS_URL}/log/l-1/undo`).flush({ code: 'Failed' }, { status: 500, statusText: 'Server Error' });
      expect(cards()[0].card.canUndo).toBe(true);

      service.undoCard(cards()[0].key);
      http.expectOne(`${ACTIONS_URL}/log/l-1/undo`).flush({ code: 'NotUndoable' }, { status: 409, statusText: 'Conflict' });
      expect(cards()[0].card).toEqual(expect.objectContaining({ state: 'executed', canUndo: false }));
    });
  });
});

describe('AssistantTurnService with the real stream reader: the navigate event', () => {
  const streamOf = (text: string): Response =>
    new Response(
      new ReadableStream<Uint8Array>({
        start(controller) {
          controller.enqueue(new TextEncoder().encode(text));
          controller.close();
        },
      }),
      { status: 200, headers: { 'Content-Type': 'text/event-stream' } },
    );
  const navigate = (data: string): string => `event: navigate\ndata: ${data}\n\n`;

  afterEach(() => {
    vi.unstubAllGlobals();
    TestBed.resetTestingModule();
  });

  it('acts only on the add dialog of a known kind and ignores every other target or kind of the server', async () => {
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue(
        streamOf(
          navigate('{"target":"settings","kind":"Signal"}') +
            navigate('{"target":"add_account","kind":"Fax"}') +
            navigate('{"target":"add_account","kind":"signal"}') +
            navigate('{"target":"add_account","kind":"__proto__"}') +
            navigate('{"target":"add_account","kind":"Mastodon"}') +
            'event: done\ndata: {}\n\n',
        ),
      ),
    );
    TestBed.configureTestingModule({
      imports: [TranslateModule.forRoot()],
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: SessionExpiryService, useValue: { end: vi.fn() } }],
    });
    const turns = TestBed.inject(AssistantTurnService);
    const kinds: string[] = [];
    turns.navigations.subscribe((kind) => kinds.push(kind));

    await turns.send('Open it');

    expect(kinds).toEqual(['Mastodon']);
  });
});
