// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { AssistantAnswerEvent } from '../../domain/models/assistant/assistant-answer-event.type';
import { AssistantHistoryItem } from '../../domain/models/assistant/assistant-history-item.interface';
import { AssistantStreamEvent } from '../../domain/models/assistant/assistant-stream-event.type';
import { DataAssistantStreamService } from '../../infrastructure/api/data-assistant-stream.service';
import { SessionExpiryService } from '../session/session-expiry.service';
import { AssistantTurnService } from './assistant-turn.service';

const HISTORY_URL = '/api/assistant/history';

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
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: DataAssistantStreamService, useValue: { open: fake.open } },
        { provide: SessionExpiryService, useValue: { end: endSession } },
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
      expect(fake.open).toHaveBeenCalledWith('What is open?', expect.any(AbortSignal));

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
        { key: 'a', role: 'User', content: 'Hello' },
        { key: 'b', role: 'Assistant', content: '<b>Hi</b>' },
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
});
