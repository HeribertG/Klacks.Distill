// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { StartGreetingAnswer } from '../../../domain/models/assistant/start-greeting-answer.interface';
import { AssistantErrorCode } from '../../../domain/models/assistant/assistant-error-code.type';
import { settle, textOf } from '../../../testing/dom.testing';
import { startGreetingOf } from '../../../testing/start-greeting.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantTranscriptComponent } from './assistant-transcript.component';

const HISTORY_URL = '/api/assistant/history';
const ERROR_TEXTS: Readonly<Record<AssistantErrorCode, string>> = {
  NoModel: 'No AI model is set as the default. Choose one in the AI settings.',
  BudgetUsedUp: 'The daily token limit would be exceeded. Raise it in the AI settings or try again tomorrow.',
  TurnRunning: 'Another question is still being answered. Wait a moment and try again.',
  ProviderFailed: 'The AI provider did not answer (error or time limit). Try again.',
  ProviderRateLimited: 'The AI provider is busy right now. Try again in a moment.',
  TooManyRounds: 'The assistant would have needed too many steps. Ask a more specific question.',
  InvalidRequest: 'The question was not accepted. A question must not be empty and may have at most 2000 characters.',
  PseudonymRefused: 'Nothing was sent: a name or number that should have been masked was found in the request.',
  Internal: 'Something went wrong in Distill. Try again.',
  Unreachable: 'Distill cannot be reached, or the connection broke. Try again.',
  SessionEnded: 'Your session has ended. Sign in again.',
};

describe('AssistantTranscriptComponent', () => {
  let fixture: ComponentFixture<AssistantTranscriptComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let turns: AssistantTurnService;

  const open = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AssistantTranscriptComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    turns = TestBed.inject(AssistantTurnService);
    fixture = TestBed.createComponent(AssistantTranscriptComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const clearButton = (): HTMLButtonElement => host.querySelector('#assistant-clear') as HTMLButtonElement;
  const mockConfirm = (result: Promise<unknown>) => {
    const configure = vi.fn();
    const modalOpen = vi
      .spyOn(TestBed.inject(NgbModal), 'open')
      .mockReturnValue({ componentInstance: { configure }, result, dismiss: vi.fn() } as unknown as NgbModalRef);
    return { modalOpen, configure };
  };

  afterEach(() => http.verify());

  it('shows the lines as plain text and never as HTML', async () => {
    await open();
    turns.messages.set([
      { key: '1', role: 'User', content: '<img src=x onerror=alert(1)> Who is <b>Anna</b>?' },
      { key: '2', role: 'Assistant', content: 'Line one\n<script>alert(2)</script>' },
    ]);
    await settle(fixture);

    const lines = Array.from(host.querySelectorAll('.line-text')).map((element) => element.textContent);
    expect(lines).toEqual(['<img src=x onerror=alert(1)> Who is <b>Anna</b>?', 'Line one\n<script>alert(2)</script>']);
    expect(host.querySelector('.transcript-body img, .transcript-body b, .transcript-body script')).toBeNull();
    expect(Array.from(host.querySelectorAll('.line-role')).map((element) => textOf(element))).toEqual(['You', 'Assistant']);
  });

  it('shows the small no-lookup icon with its tooltip text only on an answer marked without lookup', async () => {
    await open();
    turns.messages.set([
      { key: '1', role: 'User', content: 'How many notes?' },
      { key: '2', role: 'Assistant', content: 'You have 12 notes.', withoutLookup: true },
      { key: '3', role: 'Assistant', content: 'You have 3 notes.' },
    ]);
    await settle(fixture);

    const icons = host.querySelectorAll('.without-lookup');
    expect(icons.length).toBe(1);
    expect(icons[0].closest('.line')?.querySelector('.line-text')?.textContent).toBe('You have 12 notes.');
    expect(icons[0].getAttribute('aria-label')).toBe('Answered without looking anything up: the numbers in it were not checked against your data.');
    expect(icons[0].getAttribute('tabindex')).toBe('0');
  });

  it('shows a hint instead of lines while there is no thread, and not while an answer is coming', async () => {
    await open();
    expect(textOf(host.querySelector('.empty'))).toContain('No conversation yet');

    turns.running.set(true);
    await settle(fixture);
    expect(host.querySelector('.empty')).toBeNull();
  });

  it('shows the running hint, with the translated label of the skill that runs', async () => {
    await open();
    turns.running.set(true);
    await settle(fixture);
    expect(textOf(host.querySelector('#assistant-running'))).toBe('The assistant is answering …');

    turns.currentSkill.set('get_token_budget');
    await settle(fixture);
    expect(textOf(host.querySelector('#assistant-running'))).toBe('Checking the token budget …');

    turns.currentSkill.set('something_new');
    await settle(fixture);
    expect(textOf(host.querySelector('#assistant-running'))).toBe('Working on it …');
  });

  it.each(Object.entries(ERROR_TEXTS))('shows the text of the error code %s, in words and not as a key or a code', async (code, text) => {
    await open();
    turns.errorCode.set(code as AssistantErrorCode);
    await settle(fixture);

    expect(textOf(host.querySelector('#assistant-error'))).toBe(text);
  });

  it('shows a failed spoken reply in words, and nothing while there is none', async () => {
    await open();
    expect(host.querySelector('#assistant-speech-error')).toBeNull();

    TestBed.inject(AssistantSpeechService).failureKey.set('speech.voice-error.busy');
    await settle(fixture);

    expect(textOf(host.querySelector('#assistant-speech-error'))).toBe('Speech output is busy right now. Ask again if you want to hear the answer.');
  });

  it('has icon commands with a label and no text, the delete one in the danger tone', async () => {
    await open();
    turns.messages.set([{ key: '1', role: 'User', content: 'Hi' }]);
    await settle(fixture);

    const buttons = Array.from(host.querySelectorAll('button'));
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual(['Delete conversation', 'Hide conversation']);
    expect(buttons.map((button) => button.getAttribute('title'))).toEqual(['Delete conversation', 'Hide conversation']);
    expect(buttons.map((button) => textOf(button))).toEqual(['', '']);
    expect(clearButton().classList.contains('tone-danger')).toBe(true);
  });

  it('hides the overlay with the close icon', async () => {
    await open();
    turns.overlayOpen.set(true);

    (host.querySelector('#assistant-close') as HTMLButtonElement).click();

    expect(turns.overlayOpen()).toBe(false);
  });

  describe('delete conversation', () => {
    const withThread = async (): Promise<void> => {
      await open();
      turns.messages.set([{ key: '1', role: 'User', content: 'Hi' }]);
      await settle(fixture);
    };
    const answerConfirm = async (): Promise<void> => {
      await settle(fixture);
      await Promise.resolve();
      await settle(fixture);
    };

    it('is off while there is nothing to delete and while a turn runs', async () => {
      await open();
      expect(clearButton().disabled).toBe(true);

      turns.messages.set([{ key: '1', role: 'User', content: 'Hi' }]);
      await settle(fixture);
      expect(clearButton().disabled).toBe(false);

      turns.running.set(true);
      await settle(fixture);
      expect(clearButton().disabled).toBe(true);
    });

    it('asks first and sends nothing before the answer', async () => {
      await withThread();
      const { modalOpen, configure } = mockConfirm(new Promise(() => undefined));

      clearButton().click();
      await settle(fixture);

      expect(modalOpen).toHaveBeenCalledTimes(1);
      expect(configure).toHaveBeenCalledWith({
        titleKey: 'assistant.clear.title',
        message: 'The whole conversation with the assistant (kept for 30 days) is deleted. This cannot be undone. Your notes are not touched.',
        confirmKey: 'assistant.clear.confirm',
      });
      http.expectNone({ method: 'DELETE', url: HISTORY_URL });
      expect(turns.messages().length).toBe(1);
    });

    it('calls DELETE after the confirmation and empties the thread', async () => {
      await withThread();
      mockConfirm(Promise.resolve(true));

      clearButton().click();
      await answerConfirm();
      http.expectOne({ method: 'DELETE', url: HISTORY_URL }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);

      expect(turns.messages()).toEqual([]);
    });

    it('sends nothing when the question is dismissed', async () => {
      await withThread();
      mockConfirm(Promise.reject(new Error('dismissed')));

      clearButton().click();
      await answerConfirm();

      http.expectNone({ method: 'DELETE', url: HISTORY_URL });
      expect(turns.messages().length).toBe(1);
    });
  });

  describe('the start greeting', () => {
    const greet = async (answer: StartGreetingAnswer): Promise<void> => {
      TestBed.inject(StartGreetingService).start();
      http.expectOne({ method: 'POST', url: '/api/assistant/welcome' }).flush(answer);
      await settle(fixture);
    };
    const greetingLine = (): HTMLElement | null => host.querySelector('#assistant-greeting-line');

    afterEach(() => globalThis.localStorage.clear());

    it('shows no line and the empty hint while there is no greeting', async () => {
      await open();

      expect(greetingLine()).toBeNull();
      expect(host.querySelector('.empty')).not.toBeNull();
    });

    it('shows the greeting as the first line, before the thread, and no longer the empty hint', async () => {
      await open();
      turns.messages.set([{ key: '1', role: 'User', content: 'Question' }]);
      await greet(startGreetingOf({ kind: 'Short' }));

      const lines = Array.from(host.querySelectorAll('.line')).map((line) => textOf(line.querySelector('.line-text')));
      expect(lines).toEqual(['Welcome back.', 'Question']);
      expect(host.querySelector('.empty')).toBeNull();
    });

    it('shows markup of the model as literal text: no element, no link', async () => {
      await open();
      const markup = '<b>x</b><a href="https://example.com">y</a><img src=x onerror=alert(1)>';
      await greet(startGreetingOf({ source: 'Model', text: markup }));

      expect(greetingLine()?.querySelector('.line-text')?.textContent).toBe(markup);
      expect(greetingLine()?.querySelector('b, a, img, script')).toBeNull();
    });

    it('is not a line of the thread: the thread stays empty and cannot be deleted for it', async () => {
      await open();
      await greet(startGreetingOf({ kind: 'Short' }));

      expect(turns.messages()).toEqual([]);
      expect(clearButton().disabled).toBe(true);
    });
  });
});
