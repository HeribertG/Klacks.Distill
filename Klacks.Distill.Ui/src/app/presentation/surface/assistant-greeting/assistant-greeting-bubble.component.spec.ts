// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { readFileSync } from 'fs';
import { dirname, join } from 'path';
import { fileURLToPath } from 'url';
import { signal, WritableSignal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { of } from 'rxjs';
import { AssistantSpeechService } from '../../../application/assistant/assistant-speech.service';
import { FirstStepGuideService } from '../../../application/assistant/first-step-guide.service';
import { AssistantTurnService } from '../../../application/assistant/assistant-turn.service';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { StartGreetingService } from '../../../application/assistant/start-greeting.service';
import { WAIT } from '../../../application/polling/wait.token';
import { StartGreetingAnswer } from '../../../domain/models/assistant/start-greeting-answer.interface';
import { ChannelSetupOverview } from '../../../domain/models/channel-setup/channel-setup-overview.interface';
import { channelSetupEntryOf, channelSetupOverviewOf } from '../../../testing/channel-setup.testing';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { DataStartGreetingService } from '../../../infrastructure/api/data-start-greeting.service';
import { settle, textOf } from '../../../testing/dom.testing';
import { ManualWait } from '../../../testing/manual-wait.testing';
import { factsOf, startGreetingOf } from '../../../testing/start-greeting.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AssistantGreetingBubbleComponent } from './assistant-greeting-bubble.component';

const HERE = dirname(fileURLToPath(import.meta.url));
const MARKUP = '<b>bold</b> <a href="https://example.com/x">link</a> <img src="x" onerror="alert(1)"> <script>alert(2)</script>';

describe('AssistantGreetingBubbleComponent', () => {
  let fixture: ComponentFixture<AssistantGreetingBubbleComponent>;
  let host: HTMLElement;
  let greeting: StartGreetingService;
  let enabled: WritableSignal<boolean>;
  let speaking: WritableSignal<boolean>;
  let failureKey: WritableSignal<string | null>;
  let speakGreeting: ReturnType<typeof vi.fn>;
  let stop: ReturnType<typeof vi.fn>;
  let closed: number;
  let lead: ReturnType<typeof vi.fn>;
  let overview: WritableSignal<ChannelSetupOverview | null>;
  let reminderOverview: ChannelSetupOverview;
  let loadOverview: ReturnType<typeof vi.fn>;
  let continueGuide: ReturnType<typeof vi.fn>;
  let openSelection: ReturnType<typeof vi.fn>;
  let wait: ManualWait;

  const show = async (answer: StartGreetingAnswer): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AssistantGreetingBubbleComponent],
      providers: [
        englishTranslation(),
        { provide: DataStartGreetingService, useValue: { welcome: () => of(answer) } },
        { provide: AssistantTurnService, useValue: { overlayOpen: signal(false) } },
        { provide: AssistantSpeechService, useValue: { enabled, greetingSpoken: speaking, failureKey, speakGreeting, stop } },
        { provide: FirstStepGuideService, useValue: { lead } },
        { provide: ChannelSetupGuideService, useValue: { overview, loadOverview, continueGuide, openSelection } },
        { provide: WAIT, useValue: wait.wait },
      ],
    });
    useEnglish();
    greeting = TestBed.inject(StartGreetingService);
    greeting.start();
    fixture = TestBed.createComponent(AssistantGreetingBubbleComponent);
    fixture.componentInstance.closed.subscribe(() => closed++);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };
  const bubble = (): HTMLElement | null => host.querySelector('#assistant-greeting');
  const playButton = (): HTMLButtonElement | null => host.querySelector('button.greeting-speak');
  const closeButton = (): HTMLButtonElement | null => host.querySelector('#assistant-greeting-close');
  const guideOffer = (): HTMLElement | null => host.querySelector('#assistant-greeting-guide');
  const yesButton = (): HTMLButtonElement | null => host.querySelector('#assistant-greeting-guide-yes');
  const laterButton = (): HTMLButtonElement | null => host.querySelector('#assistant-greeting-guide-later');
  const welcome = (firstStep: 'ConnectAi' | 'ConnectSource'): StartGreetingAnswer => startGreetingOf({ facts: factsOf({ firstStep }) });

  beforeEach(() => {
    globalThis.localStorage.clear();
    wait = new ManualWait();
    enabled = signal(true);
    speaking = signal(false);
    failureKey = signal<string | null>(null);
    speakGreeting = vi.fn();
    stop = vi.fn();
    closed = 0;
    lead = vi.fn();
    overview = signal<ChannelSetupOverview | null>(null);
    reminderOverview = channelSetupOverviewOf({
      state: 'Postponed',
      channels: [
        channelSetupEntryOf(),
        channelSetupEntryOf({ kind: 'Telegram', nameKey: 'account-kind.telegram', chosen: true }),
        channelSetupEntryOf({ kind: 'Signal', nameKey: 'account-kind.signal', chosen: true }),
      ],
      open: ['Telegram', 'Signal'],
    });
    loadOverview = vi.fn(() => overview.set(reminderOverview));
    continueGuide = vi.fn();
    openSelection = vi.fn();
  });

  afterEach(() => {
    globalThis.localStorage.clear();
    TestBed.resetTestingModule();
  });

  it('is a status region that is there before the greeting, so a screen reader says the greeting when it appears', async () => {
    await show(startGreetingOf({ kind: 'Short' }));

    expect(host.querySelector('[role="status"]')).not.toBeNull();
    expect(host.querySelector('[role="status"] #assistant-greeting-text')).not.toBeNull();
  });

  it('shows the sentence of the greeting', async () => {
    await show(startGreetingOf({ kind: 'Short' }));

    expect(textOf(host.querySelector('#assistant-greeting-text'))).toBe('Welcome back.');
  });

  it('shows markup in a text of the model as literal text: no element, no link, no handler, no script', async () => {
    await show(startGreetingOf({ source: 'Model', text: MARKUP }));

    const text = host.querySelector('#assistant-greeting-text') as HTMLElement;
    expect(text.textContent).toBe(MARKUP);
    expect(text.children).toHaveLength(0);
    expect(host.querySelector('a, b, img, script, [onerror]')).toBeNull();
    expect(text.innerHTML).toContain('&lt;b&gt;bold&lt;/b&gt;');
  });

  it('has no innerHTML binding and no link in its template', () => {
    const template = readFileSync(join(HERE, 'assistant-greeting-bubble.component.html'), 'utf8');

    expect(template).not.toMatch(/innerHTML|\[outerHTML\]|bypassSecurityTrust|<a[\s>]/);
  });

  it('has icon commands with a label and no text: read aloud and close', async () => {
    await show(startGreetingOf({ kind: 'Short' }));

    const buttons = Array.from(host.querySelectorAll('button'));
    expect(buttons.map((button) => button.getAttribute('aria-label'))).toEqual(['Read the greeting aloud', 'Close the greeting']);
    expect(buttons.map((button) => button.getAttribute('title'))).toEqual(['Read the greeting aloud', 'Close the greeting']);
    expect(buttons.map((button) => textOf(button))).toEqual(['', '']);
    expect(buttons.every((button) => button.querySelector('svg') !== null)).toBe(true);
  });

  it('reads the greeting aloud only on a click, never by itself', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    expect(speakGreeting).not.toHaveBeenCalled();

    playButton()?.click();

    expect(speakGreeting).toHaveBeenCalledExactlyOnceWith('Welcome back.');
  });

  it('offers no read-aloud icon while the voice is not ready or the switch for spoken replies is off', async () => {
    enabled.set(false);
    await show(startGreetingOf({ kind: 'Short' }));

    expect(playButton()).toBeNull();
    expect(closeButton()).not.toBeNull();
  });

  it('turns the read-aloud icon into a stop icon while the greeting is read, and it ends the voice', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    speaking.set(true);
    await settle(fixture);

    expect(playButton()?.getAttribute('aria-label')).toBe('Stop reading aloud');
    playButton()?.click();

    expect(stop).toHaveBeenCalledOnce();
  });

  it('closes with the close icon, ends a voice that reads it, and tells the bar', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    speaking.set(true);

    closeButton()?.click();
    await settle(fixture);

    expect(bubble()).toBeNull();
    expect(stop).toHaveBeenCalledOnce();
    expect(closed).toBe(1);
    expect(greeting.bubbleOpen()).toBe(false);
  });

  it('shows nothing when there is no greeting or it was closed elsewhere', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    greeting.dismiss();
    await settle(fixture);

    expect(bubble()).toBeNull();
    expect(host.querySelector('button')).toBeNull();
  });

  it('shows the failure text of a spoken reply under the greeting', async () => {
    await show(startGreetingOf({ kind: 'Short' }));
    failureKey.set('speech.voice-error.voice-not-installed');
    await settle(fixture);

    expect(host.querySelector('#assistant-greeting-error')).not.toBeNull();
    expect(textOf(host.querySelector('#assistant-greeting-error'))).not.toContain('speech.voice-error');
  });

  describe('the offer to lead the owner to the first step of a welcome', () => {
    it('asks under the welcome whether it should lead the owner there, with the word buttons "yes" and "later"', async () => {
      await show(welcome('ConnectAi'));

      expect(textOf(host.querySelector('#assistant-greeting-text'))).toBe(
        'Welcome! Glad you chose Distill. I will help you set it up. First, connect an AI provider: in "Settings", section "AI".',
      );
      expect(textOf(host.querySelector('#assistant-greeting-guide-question'))).toBe('Shall I take you there?');
      expect(textOf(yesButton())).toBe('Yes, show me');
      expect(textOf(laterButton())).toBe('Later');
      expect(host.querySelector('[role="status"] #assistant-greeting-guide')).not.toBeNull();
    });

    it('leads to the AI with "yes", closes the bubble and leaves the focus to the settings page', async () => {
      await show(welcome('ConnectAi'));
      speaking.set(true);

      yesButton()?.click();
      await settle(fixture);

      expect(lead).toHaveBeenCalledExactlyOnceWith('ConnectAi');
      expect(bubble()).toBeNull();
      expect(greeting.bubbleOpen()).toBe(false);
      expect(stop).toHaveBeenCalledOnce();
      expect(closed).toBe(0);
    });

    it('says for the step "connect a source" that the AI is ready and asks whether to start the channel guide, naming no example channel', async () => {
      await show(welcome('ConnectSource'));

      expect(textOf(host.querySelector('#assistant-greeting-text'))).toBe(
        'Welcome! Glad you chose Distill. I will help you set it up. Your AI is ready. Now I can help you connect your channels, one after the other.',
      );
      expect(textOf(host.querySelector('#assistant-greeting-guide-question'))).toBe('Shall we start?');
      expect(textOf(yesButton())).toBe('Yes, show me');
    });

    it('opens the selection of the channel guide with "yes" for the step "connect a source", not the plain accounts', async () => {
      await show(welcome('ConnectSource'));

      yesButton()?.click();
      await settle(fixture);

      expect(openSelection).toHaveBeenCalledOnce();
      expect(lead).not.toHaveBeenCalled();
      expect(bubble()).toBeNull();
    });

    it('removes only the question with "later", also for a bubble made anew (bar folded and unfolded): the greeting stays, nothing is opened, the focus goes to the close icon', async () => {
      await show(welcome('ConnectAi'));

      laterButton()?.click();
      await settle(fixture);

      expect(guideOffer()).toBeNull();
      expect(bubble()).not.toBeNull();
      expect(textOf(host.querySelector('#assistant-greeting-text'))).toContain('Welcome!');
      expect(lead).not.toHaveBeenCalled();
      expect(closed).toBe(0);
      expect(document.activeElement).toBe(closeButton());

      const again = TestBed.createComponent(AssistantGreetingBubbleComponent);
      await settle(again);
      expect((again.nativeElement as HTMLElement).querySelector('#assistant-greeting-text')).not.toBeNull();
      expect((again.nativeElement as HTMLElement).querySelector('#assistant-greeting-guide')).toBeNull();
    });

    it('offers nothing for a greeting without a first step or a short greeting', async () => {
      await show(startGreetingOf({ kind: 'Short', facts: factsOf({ firstStep: 'ConnectAi' }) }));
      expect(guideOffer()).toBeNull();
      TestBed.resetTestingModule();

      await show(startGreetingOf({ facts: factsOf({ firstStep: 'None' }) }));
      expect(guideOffer()).toBeNull();
    });

    it('still leads to the AI with "yes" for the step "connect an AI", without the channel guide', async () => {
      await show(welcome('ConnectAi'));

      yesButton()?.click();

      expect(lead).toHaveBeenCalledExactlyOnceWith('ConnectAi');
      expect(openSelection).not.toHaveBeenCalled();
    });
  });

  describe('the reminder of the channel guide', () => {
    const reminder = (): HTMLElement | null => host.querySelector('#assistant-greeting-channels');
    const continueButton = (): HTMLButtonElement | null => host.querySelector('#assistant-greeting-channels-continue');
    const reminderLater = (): HTMLButtonElement | null => host.querySelector('#assistant-greeting-channels-later');
    const continuing = (facts = factsOf({ firstStep: 'ContinueChannelSetup', newNotes: 2 })): StartGreetingAnswer => startGreetingOf({ facts });

    it('names the open channels under the greeting, loads the guide once, and keeps them out of the sentence that is read aloud', async () => {
      await show(continuing());

      expect(loadOverview).toHaveBeenCalledOnce();
      expect(textOf(reminder()?.querySelector('p') ?? null)).toBe('Still open in the channel guide: Telegram, Signal.');
      expect(textOf(continueButton())).toBe('Continue');
      expect(textOf(reminderLater())).toBe('Later');
      expect(host.querySelector('[role="status"] #assistant-greeting-channels')).not.toBeNull();
      expect(textOf(host.querySelector('#assistant-greeting-text'))).not.toContain('Telegram');
      expect(greeting.text()).not.toContain('Telegram');
      expect(guideOffer()).toBeNull();

      playButton()?.click();
      expect(speakGreeting).toHaveBeenCalledOnce();
      expect(speakGreeting.mock.calls[0][0]).not.toContain('Telegram');
    });

    it('shows the reminder also under a greeting worded by the model, whose text stays exactly the model text', async () => {
      await show(startGreetingOf({ source: 'Model', text: 'Good morning, two new notes.', facts: factsOf({ firstStep: 'ContinueChannelSetup', newNotes: 2 }) }));

      expect(textOf(host.querySelector('#assistant-greeting-text'))).toBe('Good morning, two new notes.');
      expect(greeting.text()).toBe('Good morning, two new notes.');
      expect(textOf(reminder()?.querySelector('p') ?? null)).toBe('Still open in the channel guide: Telegram, Signal.');
    });

    it('continues the guide with "Continue" and closes the bubble', async () => {
      await show(continuing());

      continueButton()?.click();
      await settle(fixture);

      expect(continueGuide).toHaveBeenCalledOnce();
      expect(bubble()).toBeNull();
      expect(closed).toBe(0);
    });

    it('removes only the reminder with "Later": the greeting stays, nothing is continued, the focus goes to the close icon', async () => {
      await show(continuing());

      reminderLater()?.click();
      await settle(fixture);

      expect(reminder()).toBeNull();
      expect(bubble()).not.toBeNull();
      expect(continueGuide).not.toHaveBeenCalled();
      expect(document.activeElement).toBe(closeButton());
    });

    it('names the open channels in the new language after a language change while the bubble is open', async () => {
      reminderOverview = channelSetupOverviewOf({ state: 'Postponed', channels: [channelSetupEntryOf({ chosen: true })], open: ['Imap'] });
      await show(continuing());
      expect(textOf(reminder()?.querySelector('p') ?? null)).toBe('Still open in the channel guide: Mailbox (e-mail).');

      TestBed.inject(TranslateService).use('de');
      await settle(fixture);

      expect(textOf(reminder()?.querySelector('p') ?? null)).toBe('Noch offen in der Kanal-Führung: Postfach (E-Mail).');
    });

    it('names only the kinds this page knows, and shows no reminder when only unknown kinds are open', async () => {
      const unknownKind = 'Fax' as unknown as SourceKind;
      reminderOverview = channelSetupOverviewOf({ state: 'Postponed', channels: [channelSetupEntryOf({ chosen: true })], open: [unknownKind] });
      await show(continuing());
      expect(reminder()).toBeNull();
    });

    it('shows no reminder while no channel is open, and loads nothing for a greeting without the reminder', async () => {
      reminderOverview = channelSetupOverviewOf({ state: 'Postponed', open: [] });
      await show(continuing());
      expect(loadOverview).toHaveBeenCalledOnce();
      expect(reminder()).toBeNull();
      TestBed.resetTestingModule();
      loadOverview.mockClear();

      await show(startGreetingOf({ facts: factsOf({ firstStep: 'None', newNotes: 2 }) }));
      expect(loadOverview).not.toHaveBeenCalled();
      expect(reminder()).toBeNull();
    });
  });

  describe('closing by itself', () => {
    it('closes after its time when the owner leaves it alone', async () => {
      await show(startGreetingOf({ kind: 'Short' }));

      wait.elapse();
      await settle(fixture);

      expect(bubble()).toBeNull();
    });

    it.each([
      ['the pointer is over it', 'pointerenter', 'pointerleave'],
      ['the focus is inside it', 'focusin', 'focusout'],
    ])('waits while %s and counts the full time again after it left', async (_, enter, leave) => {
      await show(startGreetingOf({ kind: 'Short' }));

      (bubble() as HTMLElement).dispatchEvent(new Event(enter, { bubbles: true }));
      await settle(fixture);
      expect(wait.pendingCount).toBe(0);

      (bubble() as HTMLElement).dispatchEvent(new Event(leave, { bubbles: true }));
      await settle(fixture);
      expect(wait.pendingCount).toBe(1);
      expect(bubble()).not.toBeNull();

      wait.elapse();
      await settle(fixture);
      expect(bubble()).toBeNull();
    });

    it('keeps the timer off while the focus moves from the play icon to the close icon inside the bubble', async () => {
      await show(startGreetingOf({ kind: 'Short' }));

      (playButton() as HTMLButtonElement).focus();
      await settle(fixture);
      (playButton() as HTMLButtonElement).dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: closeButton() }));
      (closeButton() as HTMLButtonElement).focus();
      await settle(fixture);

      expect(greeting.ownerAtBubble()).toBe(true);
      expect(wait.pendingCount).toBe(0);
      expect(bubble()).not.toBeNull();
    });

    it('counts the focus as gone when it leaves to nowhere (the focused element was removed or the page lost it)', async () => {
      await show(startGreetingOf({ kind: 'Short' }));
      (closeButton() as HTMLButtonElement).focus();
      await settle(fixture);

      (closeButton() as HTMLButtonElement).dispatchEvent(new FocusEvent('focusout', { bubbles: true, relatedTarget: null }));
      await settle(fixture);

      expect(greeting.ownerAtBubble()).toBe(false);
      expect(wait.pendingCount).toBe(1);
    });

    it('after "later" and the pointer leaving, waits while the focus sits on the close icon and closes the full time after the focus left', async () => {
      await show(welcome('ConnectSource'));
      (bubble() as HTMLElement).dispatchEvent(new Event('pointerenter'));
      laterButton()?.click();
      await settle(fixture);
      expect(document.activeElement).toBe(closeButton());

      (bubble() as HTMLElement).dispatchEvent(new Event('pointerleave'));
      await settle(fixture);
      expect(wait.pendingCount).toBe(0);

      (closeButton() as HTMLButtonElement).blur();
      await settle(fixture);
      expect(wait.pendingCount).toBe(1);
      expect(bubble()).not.toBeNull();

      wait.elapse();
      await settle(fixture);
      expect(bubble()).toBeNull();
    });
  });
});
