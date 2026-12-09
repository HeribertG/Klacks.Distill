// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The state of the assistant for the bar and the transcript: the running thread, whether a turn runs, the skill that runs now, the
 * code of the last failure and whether the transcript overlay is open. A turn is one question and one streamed answer: send adds the
 * question and grows the answer with each content event; stop aborts the request and ends the turn at once; a failure is kept as
 * a code, never as text. There is one thread: loadHistory reads what the API holds (the last 30 days), clearHistory deletes all of
 * it. The question is never repeated by the client. answerEvents tells a listener (the spoken reply) when an answer begins, each
 * piece of its text as shown, and whether it ended or was cut off; history and failures of other actions say nothing. An answer that
 * holds a number although no skill ran in its turn is marked withoutLookup when the turn ends. Actions: a proposed action becomes a
 * card line (a newer one replaces an older open card); its question is read aloud after the answer. Every question carries the id of
 * the open card, so a plain "yes" confirms it on the server, and the page language. A result updates the card with the same id (or
 * adds one for a direct action); confirmCard, cancelCard and undoCard act on a card by its line key, one at a time (actionBusy). An
 * undo that the server refuses for good (changed meanwhile, not undoable, gone) ends the undo offer; any other failure keeps it and
 * shows the failure code.
 * Cards are not part of the stored thread: after a reload only their fixed lines remain. askSetupHelp sends the fixed sentence
 * that asks for help where a setup playbook ends, marked as setup help (it carries no card to confirm); it answers false while
 * another turn runs.
 * @param messages - The lines of the thread, oldest first
 * @param running - A turn is running
 * @param currentSkill - The name of the skill the assistant uses at this moment, else null
 * @param errorCode - Why the last action failed, else null
 * @param overlayOpen - The transcript overlay is shown
 * @param clearing - The deletion of the thread is running
 * @param actionBusy - A confirm, cancel or undo of a card is running
 * @param navigations - The kinds whose add dialog the assistant asked to open (the navigate event)
 * @param guideOpenings - The assistant asked to open the channel setup guide (the navigate event to the guide)
 */
import { inject, Injectable, signal } from '@angular/core';
import { TranslateService } from '@ngx-translate/core';
import { Subject, Subscription } from 'rxjs';
import { ASSISTANT_ACTION_QUESTION_KEY, ASSISTANT_ACTION_SPOKEN_PAUSE, AssistantActionErrorCodes } from '../../domain/constants/assistant-action.constants';
import { ASSISTANT_MESSAGE_MAX_CHARS, SETUP_HELP_ASK_KEY } from '../../domain/constants/assistant.constants';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { AssistantActionCard } from '../../domain/models/assistant/assistant-action-card.interface';
import { AssistantAnswerEvent } from '../../domain/models/assistant/assistant-answer-event.type';
import { AssistantErrorCode } from '../../domain/models/assistant/assistant-error-code.type';
import { AssistantHistoryItem } from '../../domain/models/assistant/assistant-history-item.interface';
import { AssistantMessage } from '../../domain/models/assistant/assistant-message.interface';
import { AssistantRole } from '../../domain/models/assistant/assistant-role.type';
import { AssistantStreamEvent } from '../../domain/models/assistant/assistant-stream-event.type';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { mergedCard } from '../../domain/helpers/assistant-action.helper';
import { answeredWithoutLookup } from '../../domain/helpers/assistant-lookup-hint.helper';
import { routeErrorCodeOf } from '../../domain/helpers/route-error-code.helper';
import { DataAssistantActionsService } from '../../infrastructure/api/data-assistant-actions.service';
import { DataAssistantHistoryService } from '../../infrastructure/api/data-assistant-history.service';
import { DataAssistantStreamService } from '../../infrastructure/api/data-assistant-stream.service';
import { CLOCK } from '../polling/clock.token';
import { LanguageService } from '../preferences/language.service';
import { SessionExpiryService } from '../session/session-expiry.service';
import { statusOf } from '../shared/http-status.helper';

const LOCAL_KEY_PREFIX = 'local-';
const fromHistory = (item: AssistantHistoryItem): AssistantMessage => ({
  key: item.id,
  role: item.role,
  content: item.content,
  createdUtc: item.createdUtc,
});

const failureOf = (error: unknown): AssistantErrorCode => {
  const status = statusOf(error);
  if (status === HttpStatus.UNAUTHORIZED) return 'SessionEnded';
  return status === HttpStatus.UNREACHABLE ? 'Unreachable' : 'Internal';
};

@Injectable({ providedIn: 'root' })
export class AssistantTurnService {
  private readonly stream = inject(DataAssistantStreamService);
  private readonly history = inject(DataAssistantHistoryService);
  private readonly expiry = inject(SessionExpiryService);
  private readonly actions = inject(DataAssistantActionsService);
  private readonly language = inject(LanguageService);
  private readonly translate = inject(TranslateService);
  private readonly clock = inject(CLOCK);

  readonly messages = signal<readonly AssistantMessage[]>([]);
  readonly running = signal(false);
  readonly currentSkill = signal<string | null>(null);
  readonly errorCode = signal<AssistantErrorCode | null>(null);
  readonly overlayOpen = signal(false);
  readonly clearing = signal(false);
  readonly actionBusy = signal(false);
  readonly answerEvents = new Subject<AssistantAnswerEvent>();
  private readonly navigationRequests = new Subject<SourceKind>();
  readonly navigations = this.navigationRequests.asObservable();
  private readonly guideRequests = new Subject<void>();
  readonly guideOpenings = this.guideRequests.asObservable();

  private openTurn: number | null = null;
  private turnCounter = 0;
  private controller: AbortController | null = null;
  private localCounter = 0;
  private loading: Subscription | null = null;
  private clearingRequest: Subscription | null = null;

  async send(text: string, setupHelp = false): Promise<boolean> {
    const message = text.trim();
    if (this.running() || message === '' || message.length > ASSISTANT_MESSAGE_MAX_CHARS) return false;
    const controller = new AbortController();
    this.controller = controller;
    this.errorCode.set(null);
    this.currentSkill.set(null);
    this.running.set(true);
    this.overlayOpen.set(true);
    this.addMessage('User', message);
    const turn = ++this.turnCounter;
    this.openTurn = turn;
    this.answerEvents.next({ kind: 'begin' });
    let answerKey: string | null = null;
    let ended = false;
    try {
      const confirmsPendingId = setupHelp ? null : (this.openCard()?.pendingId ?? null);
      const context = { confirmsPendingId, language: this.language.language(), setupHelp };
      for await (const event of this.stream.open(message, controller.signal, context)) {
        if (controller.signal.aborted) break;
        answerKey = this.apply(event, answerKey);
        if (this.isEnd(event)) {
          ended = true;
          break;
        }
      }
      if (!ended && !controller.signal.aborted) this.fail('Unreachable');
    } finally {
      this.settle(turn, 'cancel');
      if (this.controller === controller) {
        this.controller = null;
        this.running.set(false);
        this.currentSkill.set(null);
      }
    }
    return true;
  }

  askSetupHelp(): Promise<boolean> {
    return this.send(this.translate.instant(SETUP_HELP_ASK_KEY), true);
  }

  stop(): void {
    if (this.controller === null) return;
    this.controller.abort();
    this.controller = null;
    this.settleOpen('cancel');
    this.running.set(false);
    this.currentSkill.set(null);
  }

  loadHistory(): void {
    this.loading?.unsubscribe();
    this.loading = this.history.list().subscribe({
      next: (items) => {
        if (this.running() || this.messages().length > 0) return;
        this.messages.set(items.map(fromHistory));
      },
      error: () => undefined,
    });
  }

  clearHistory(): void {
    if (this.running() || this.clearing()) return;
    this.clearing.set(true);
    this.errorCode.set(null);
    this.clearingRequest = this.history.clear().subscribe({
      next: () => {
        this.messages.set([]);
        this.clearing.set(false);
      },
      error: (error: unknown) => {
        this.clearing.set(false);
        this.errorCode.set(failureOf(error));
      },
    });
  }

  confirmCard(key: string): void {
    const card = this.cardOf(key);
    if (card?.state !== 'pending' || card.pendingId === null || this.actionBusy() || this.running()) return;
    this.actionBusy.set(true);
    this.actions.confirm(card.pendingId).subscribe({
      next: (answer) => {
        this.updateCard(key, (old) => (answer === null ? { ...old, state: 'failed' } : mergedCard(old, answer)));
        this.actionBusy.set(false);
      },
      error: (error: unknown) => {
        this.updateCard(key, (old) => ({ ...old, state: statusOf(error) === HttpStatus.NOT_FOUND ? 'expired' : 'failed' }));
        this.actionBusy.set(false);
      },
    });
  }

  cancelCard(key: string): void {
    const card = this.cardOf(key);
    if (card?.state !== 'pending' || card.pendingId === null || this.actionBusy()) return;
    this.updateCard(key, (old) => ({ ...old, state: 'cancelled' }));
    this.actions.cancel(card.pendingId).subscribe({ error: () => undefined });
  }

  undoCard(key: string): void {
    const card = this.cardOf(key);
    if (card === null || !card.canUndo || card.logId === null || this.actionBusy() || this.running()) return;
    this.actionBusy.set(true);
    this.actions.undo(card.logId).subscribe({
      next: () => {
        this.updateCard(key, (old) => ({ ...old, state: 'undone', canUndo: false }));
        this.actionBusy.set(false);
      },
      error: (error: unknown) => {
        const code = routeErrorCodeOf(error);
        if (code === AssistantActionErrorCodes.CHANGED_MEANWHILE) {
          this.updateCard(key, (old) => ({ ...old, state: 'changed-meanwhile', canUndo: false }));
        } else if (code === AssistantActionErrorCodes.NOT_UNDOABLE || code === AssistantActionErrorCodes.ACTION_NOT_FOUND) {
          this.updateCard(key, (old) => ({ ...old, canUndo: false }));
        } else {
          this.fail(failureOf(error));
        }
        this.actionBusy.set(false);
      },
    });
  }

  toggleOverlay(): void {
    this.overlayOpen.update((open) => !open);
  }

  closeOverlay(): void {
    this.overlayOpen.set(false);
  }

  reset(): void {
    this.stop();
    this.loading?.unsubscribe();
    this.loading = null;
    this.clearingRequest?.unsubscribe();
    this.clearingRequest = null;
    this.messages.set([]);
    this.errorCode.set(null);
    this.overlayOpen.set(false);
    this.clearing.set(false);
    this.actionBusy.set(false);
  }

  private isEnd(event: AssistantStreamEvent): boolean {
    return event.kind === 'done' || event.kind === 'error';
  }

  private apply(event: AssistantStreamEvent, answerKey: string | null): string | null {
    switch (event.kind) {
      case 'content':
        this.answerEvents.next({ kind: 'text', text: event.text });
        return this.appendAnswer(event.text, answerKey);
      case 'function-call':
        this.currentSkill.set(event.skill);
        return answerKey;
      case 'function-result':
        this.currentSkill.set(null);
        return answerKey;
      case 'done':
        this.markWithoutLookup(answerKey, event.skillsUsed);
        this.settleOpen('end');
        return answerKey;
      case 'error':
        this.fail(event.code);
        return answerKey;
      case 'action-proposed':
        this.propose(event.card);
        return null;
      case 'action-result':
        this.showResult(event.card);
        return null;
      case 'navigate':
        this.navigationRequests.next(event.sourceKind);
        return answerKey;
      case 'open-guide':
        this.guideRequests.next();
        return answerKey;
      default:
        return answerKey;
    }
  }

  private propose(card: AssistantActionCard): void {
    this.messages.update((lines) =>
      lines.map((line) => (line.action?.state === 'pending' ? { ...line, action: { ...line.action, state: 'replaced' } } : line)),
    );
    this.addLine({ role: 'Assistant', content: '', action: card });
    this.answerEvents.next({ kind: 'text', text: ASSISTANT_ACTION_SPOKEN_PAUSE + this.translate.instant(ASSISTANT_ACTION_QUESTION_KEY) });
  }

  private showResult(card: AssistantActionCard): void {
    const line = card.pendingId === null ? undefined : this.messages().find((entry) => entry.action?.pendingId === card.pendingId);
    if (line === undefined) {
      this.addLine({ role: 'Assistant', content: '', action: card });
      return;
    }
    this.updateCard(line.key, (old) => mergedCard(old, card));
  }

  private openCard(): AssistantActionCard | null {
    const pending = this.messages().filter((line) => line.action?.state === 'pending');
    return pending.length === 0 ? null : (pending[pending.length - 1].action ?? null);
  }

  private cardOf(key: string): AssistantActionCard | null {
    return this.messages().find((line) => line.key === key)?.action ?? null;
  }

  private updateCard(key: string, change: (card: AssistantActionCard) => AssistantActionCard): void {
    this.messages.update((lines) =>
      lines.map((line) => (line.key === key && line.action !== undefined ? { ...line, action: change(line.action) } : line)),
    );
  }

  private settle(turn: number, kind: 'end' | 'cancel'): void {
    if (this.openTurn !== turn) return;
    this.openTurn = null;
    this.answerEvents.next({ kind });
  }

  private settleOpen(kind: 'end' | 'cancel'): void {
    if (this.openTurn !== null) this.settle(this.openTurn, kind);
  }

  private fail(code: AssistantErrorCode): void {
    this.settleOpen('cancel');
    this.errorCode.set(code);
    if (code === 'SessionEnded') {
      this.expiry.end();
    }
  }

  private markWithoutLookup(answerKey: string | null, skillsUsed: number | undefined): void {
    if (answerKey === null) return;
    this.messages.update((lines) =>
      lines.map((line) =>
        line.key === answerKey && answeredWithoutLookup(skillsUsed, line.content) ? { ...line, withoutLookup: true } : line,
      ),
    );
  }

  private appendAnswer(text: string, answerKey: string | null): string {
    if (answerKey === null) return this.addMessage('Assistant', text);
    this.messages.update((lines) => lines.map((line) => (line.key === answerKey ? { ...line, content: line.content + text } : line)));
    return answerKey;
  }

  private addMessage(role: AssistantRole, content: string): string {
    return this.addLine({ role, content });
  }

  private addLine(line: Omit<AssistantMessage, 'key' | 'createdUtc'>): string {
    const key = LOCAL_KEY_PREFIX + String(++this.localCounter);
    const createdUtc = new Date(this.clock()).toISOString();
    this.messages.update((lines) => [...lines, { key, createdUtc, ...line }]);
    return key;
  }
}
