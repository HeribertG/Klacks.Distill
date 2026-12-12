// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { Subject } from 'rxjs';
import { AssistantExplainService } from '../../../application/assistant/assistant-explain.service';
import { AssistantMicrophoneService } from '../../../application/assistant/assistant-microphone.service';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { AssistantBarCollapseService } from '../../../application/assistant/assistant-bar-collapse.service';
import { WAIT } from '../../../application/polling/wait.token';
import { ASSISTANT_BAR_COLLAPSED_MARK } from '../../../domain/constants/assistant-bar-position.constants';
import { StorageKeys } from '../../../domain/constants/storage-keys.constants';
import { AssistantStreamEvent } from '../../../domain/models/assistant/assistant-stream-event.type';
import { RecognisedSpeech } from '../../../domain/models/speech/recognised-speech.interface';
import { TestPhase } from '../../../domain/models/speech/test-phase.type';
import { DataAssistantStreamService } from '../../../infrastructure/api/data-assistant-stream.service';
import { settle } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantBarComponent } from './assistant-bar.component';

const HISTORY_URL = '/api/assistant/history';
const WELCOME_URL = '/api/assistant/welcome';
const GUIDE_AT_START_URL = '/api/channel-setup/auto-open?atStart=true';
const MICROSOFT_QUESTION = 'What is the own application id for Microsoft under "Advanced", and do I need it?';
const OVER_DIALOG = 'bar-over-dialog';

@Component({ selector: 'app-test-dialog', template: '<p>dialog</p>' })
class TestDialogComponent {}

describe('AssistantBarComponent and the explain icons', () => {
  let fixture: ComponentFixture<AssistantBarComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let turns: AssistantTurnService;
  let explain: AssistantExplainService;
  let release: () => void;
  let open: ReturnType<typeof vi.fn>;
  let speech: Record<string, unknown> & { prepare: ReturnType<typeof vi.fn> };

  const create = async (asksWelcome = true): Promise<void> => {
    const gate = new Promise<void>((resolve) => (release = resolve));
    open = vi.fn(async function* (): AsyncGenerator<AssistantStreamEvent> {
      yield { kind: 'start' };
      yield { kind: 'content', text: 'Answer' };
      await gate;
      yield { kind: 'done' };
    });
    speech = {
      refresh: vi.fn(),
      prepare: vi.fn(),
      stop: vi.fn(),
      speaking: signal(false),
      failureKey: signal<string | null>(null),
      enabled: signal(false),
      greetingSpoken: signal(false),
      speakGreeting: vi.fn(),
    };
    const mic = {
      refresh: vi.fn(),
      toggle: vi.fn(),
      cancel: vi.fn(),
      clearMessage: vi.fn(),
      available: signal(false),
      phase: signal<TestPhase>('idle'),
      listening: signal(false),
      level: signal(0),
      messageKey: signal<string | null>(null),
      transcripts: new Subject<RecognisedSpeech>(),
    };
    TestBed.configureTestingModule({
      imports: [AssistantBarComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        englishTranslation(),
        { provide: DataAssistantStreamService, useValue: { open } },
        { provide: AssistantSpeechService, useValue: speech },
        { provide: AssistantMicrophoneService, useValue: mic },
        { provide: WAIT, useValue: new ManualWait().wait },
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    turns = TestBed.inject(AssistantTurnService);
    explain = TestBed.inject(AssistantExplainService);
    TestBed.inject(Router).navigated = true;
    fixture = TestBed.createComponent(AssistantBarComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: HISTORY_URL }).flush([]);
    http.expectOne({ method: 'POST', url: GUIDE_AT_START_URL }).flush({ claimed: false, overview: null });
    if (asksWelcome) http.expectOne({ method: 'POST', url: WELCOME_URL }).flush(null, { status: 204, statusText: 'No Content' });
    await settle(fixture);
  };
  const openDialog = async (): Promise<NgbModalRef> => {
    const ref = TestBed.inject(NgbModal).open(TestDialogComponent);
    await settle(fixture);
    return ref;
  };

  beforeEach(() => globalThis.localStorage.clear());

  afterEach(() => {
    release?.();
    TestBed.inject(NgbModal).dismissAll();
    http.verify();
    globalThis.localStorage.clear();
  });

  it('makes the explain icons available while it is there, busy while a turn runs, and gone with the bar', async () => {
    await create();
    expect(explain.available()).toBe(true);
    expect(explain.busy()).toBe(false);

    explain.ask('microsoft-app-id');
    await settle(fixture);
    expect(explain.busy()).toBe(true);

    release();
    await settle(fixture);
    expect(explain.busy()).toBe(false);

    fixture.destroy();
    expect(explain.available()).toBe(false);
  });

  it('sends the fixed question of the topic in the page language like a typed one and opens the conversation', async () => {
    await create();

    explain.ask('microsoft-app-id');
    await settle(fixture);

    expect(open).toHaveBeenCalledWith(MICROSOFT_QUESTION, expect.any(AbortSignal), {
      confirmsPendingId: null,
      language: expect.any(String),
      setupHelp: false,
    });
    expect(speech.prepare).toHaveBeenCalled();
    expect(turns.overlayOpen()).toBe(true);
  });

  it('unfolds a folded bar for the answer', async () => {
    globalThis.localStorage.setItem(StorageKeys.ASSISTANT_BAR_COLLAPSED, ASSISTANT_BAR_COLLAPSED_MARK);
    await create(false);
    expect(TestBed.inject(AssistantBarCollapseService).collapsed()).toBe(true);

    explain.ask('vault');
    await settle(fixture);

    expect(TestBed.inject(AssistantBarCollapseService).collapsed()).toBe(false);
    expect(host.querySelector('app-assistant-transcript')).not.toBeNull();
  });

  it('lies above the dialog the question came from while the conversation is open, and below it again after', async () => {
    await create();
    expect(host.classList.contains(OVER_DIALOG)).toBe(false);
    await openDialog();

    explain.ask('telegram-access');
    await settle(fixture);
    expect(host.classList.contains(OVER_DIALOG)).toBe(true);

    turns.closeOverlay();
    await settle(fixture);
    expect(host.classList.contains(OVER_DIALOG)).toBe(false);

    turns.toggleOverlay();
    await settle(fixture);
    expect(host.classList.contains(OVER_DIALOG)).toBe(false);
  });

  it('goes below dialogs again when another dialog opens over the first', async () => {
    await create();
    await openDialog();
    explain.ask('telegram-access');
    await settle(fixture);
    expect(host.classList.contains(OVER_DIALOG)).toBe(true);

    await openDialog();

    expect(host.classList.contains(OVER_DIALOG)).toBe(false);
  });

  it('stays below dialogs for a question asked outside a dialog', async () => {
    await create();

    explain.ask('passes');
    await settle(fixture);
    await openDialog();

    expect(turns.overlayOpen()).toBe(true);
    expect(host.classList.contains(OVER_DIALOG)).toBe(false);
  });

  it('goes below dialogs again when the dialog closes while the conversation stays open', async () => {
    await create();
    const dialog = await openDialog();
    explain.ask('telegram-access');
    await settle(fixture);

    dialog.dismiss();
    await settle(fixture);

    expect(turns.overlayOpen()).toBe(true);
    expect(host.classList.contains(OVER_DIALOG)).toBe(false);
  });

  it('does not lift itself later over a new dialog after the first one closed', async () => {
    await create();
    const dialog = await openDialog();
    explain.ask('telegram-access');
    await settle(fixture);
    dialog.dismiss();
    await settle(fixture);
    turns.closeOverlay();
    await settle(fixture);

    await openDialog();
    turns.toggleOverlay();
    await settle(fixture);

    expect(host.classList.contains(OVER_DIALOG)).toBe(false);
  });

  it('starts no second turn when an icon is clicked while the assistant answers', async () => {
    await create();
    explain.ask('vault');
    await settle(fixture);

    expect(explain.ask('passes')).toBe(false);
    await settle(fixture);

    expect(open).toHaveBeenCalledTimes(1);
  });
});
