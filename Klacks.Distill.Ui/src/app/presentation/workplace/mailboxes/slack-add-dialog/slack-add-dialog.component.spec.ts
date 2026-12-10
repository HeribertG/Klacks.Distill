// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { SlackAccountCreated } from '../../../../domain/models/slack/slack-account-created.interface';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../../testing/username-hint.testing';
import { SlackAddDialogComponent } from './slack-add-dialog.component';

const MANIFEST_URL = '/api/slack/app-manifest';
const CREATE_URL = '/api/slack-accounts';
const LIST_URL = '/api/source-accounts';
const TOKEN = 'xoxp-1111-2222-3333-secret';
const MANIFEST = '_metadata:\n  major_version: 1\ndisplay_information:\n  name: Distill (nur lesen)\n';
const CREATED: SlackAccountCreated = { accountId: 's-1', workspaceName: 'Team Muster', workspaceDomain: 'team-muster.slack.com', slackUserName: 'anna' };

describe('SlackAddDialogComponent', () => {
  let fixture: ComponentFixture<SlackAddDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [SlackAddDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(SlackAddDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const click = async (selector: string): Promise<void> => {
    el<HTMLButtonElement>(selector).click();
    await settle(fixture);
  };
  const answerManifest = async (body: string = MANIFEST): Promise<void> => {
    http.expectOne({ method: 'GET', url: MANIFEST_URL }).flush(body);
    await settle(fixture);
  };
  const toStep = async (count: number): Promise<void> => {
    for (let index = 0; index < count; index++) await click('#slack-add-next');
  };
  const toTokenStep = async (): Promise<void> => {
    await answerManifest();
    await toStep(3);
  };
  const tokenField = (): HTMLInputElement => el<HTMLInputElement>('#slack-add-token');
  const typeToken = async (value: string = TOKEN): Promise<void> => {
    typeInto(tokenField(), value);
    await settle(fixture);
  };
  const save = (): Promise<void> => click('#slack-add-save');
  const createRequest = (): TestRequest => http.expectOne({ method: 'POST', url: CREATE_URL });
  const alertText = (): string => textOf(el('#slack-add-error'));
  const statusText = (): string => textOf(el('#slack-add-status'));
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST_URL }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const withClipboard = async (clipboard: unknown, body: () => Promise<void>): Promise<void> => {
    Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true });
    try {
      await body();
    } finally {
      Reflect.deleteProperty(navigator, 'clipboard');
    }
  };
  const flushPromises = async (): Promise<void> => {
    await Promise.resolve();
    await Promise.resolve();
    await settle(fixture);
  };
  const expectEmptyToken = (): void => {
    expect(tokenField().value).toBe('');
    expect(fixture.componentInstance.token()).toBe('');
    expect(host.innerHTML).not.toContain(TOKEN);
  };

  afterEach(() => http.verify({ ignoreCancelled: true }));

  describe('step 1: what Distill reads', () => {
    it('counts the steps and says plainly what Distill reads, what the app could read, that it never sends or marks anything read', async () => {
      await open();
      await answerManifest();

      const body = textOf(el('.modal-body'));
      expect(textOf(el('.step-count'))).toBe('Step 1 of 4');
      expect(body).toContain('only reads what is addressed to you');
      expect(body).toContain('replies in threads you write in or are mentioned in, and mentions of you');
      expect(body).toContain('also reads up to three earlier messages of the same conversation, which can be messages of other people');
      expect(body).toContain('these go to the AI provider as context');
      expect(body).toContain('never sends anything in Slack and never marks anything there as read');
      expect(body).toContain('"Distill (nur lesen)"');
      expect(body).toContain('about five minutes');
      expect(body).toContain('someone there may have to approve the app first');
      const scopes = textOf(el('.modal-body p.hint'));
      expect(scopes).toContain('read the public and private channels you are a member of (needed to find replies in threads)');
      expect(scopes).toContain('search all messages you can see in Slack, also in public channels you have not joined');
      expect(scopes).toContain("read the list of the workspace's members with their names");
      expect(scopes).toContain('Distill only searches for mentions of you and for your own posts');
      expect(scopes).toContain('Anyone who gets this key could read that much');
      expect(scopes).toContain('stores it encrypted and never shows it again');
    });

    it('goes one step only on a double click of "Next", so no step is skipped', async () => {
      await open();
      await answerManifest();

      el<HTMLButtonElement>('#slack-add-next').click();
      el<HTMLButtonElement>('#slack-add-next').click();
      await settle(fixture);

      expect(textOf(el('.step-count'))).toBe('Step 2 of 4');
    });

    it('puts the dialog focus on the heading of the first step', async () => {
      await open();
      await answerManifest();

      expect(el('#slack-add-step-heading').hasAttribute('ngbautofocus')).toBe(true);
    });

    it('reads the text for Slack once, as plain text, as soon as it opens', async () => {
      await open();

      const request = http.expectOne({ method: 'GET', url: MANIFEST_URL });
      expect(request.request.responseType).toBe('text');
      request.flush(MANIFEST);
    });

    it('has a status region and an alert region from the start', async () => {
      await open();
      await answerManifest();

      expect(host.querySelector('#slack-add-status[role="status"][aria-live="polite"]')).not.toBeNull();
      expect(host.querySelector('#slack-add-error[role="alert"][aria-live="assertive"]')).not.toBeNull();
    });

    it('is dismissed on cancel, without any request beyond the text for Slack', async () => {
      await open();
      await answerManifest();

      await click('#slack-add-cancel');

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone({ method: 'POST', url: CREATE_URL });
    });

    it('closes by itself when the session ended while the text for Slack was read (401)', async () => {
      await open();

      http.expectOne({ method: 'GET', url: MANIFEST_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    });
  });

  describe('step 2: creating the app', () => {
    it('links to the Slack app page in a new tab without opener and referrer, and says so', async () => {
      await open();
      await answerManifest();
      await toStep(1);

      const link = el<HTMLAnchorElement>('#slack-add-apps-link');
      expect(textOf(el('.step-count'))).toBe('Step 2 of 4');
      expect(link.getAttribute('href')).toBe('https://api.slack.com/apps');
      expect(link.getAttribute('target')).toBe('_blank');
      expect(link.getAttribute('rel')).toBe('noopener noreferrer');
      expect(textOf(link)).toBe('Open "Your Apps" at Slack (opens in a new tab)');
      expect(host.querySelectorAll('a').length).toBe(1);
    });

    it('says before the steps that an app that already exists is not created again, and where its user token is', async () => {
      await open();
      await answerManifest();
      await toStep(1);

      const note = el('.existing-app');
      expect(note.getAttribute('role')).toBe('note');
      expect(textOf(note)).toContain('Then do not create a new one');
      expect(textOf(note)).toContain('"Distill (nur lesen) Server"');
      expect(textOf(note)).toContain('"OAuth & Permissions"');
      expect(textOf(note)).toContain('"xoxp-"');
      expect(textOf(note)).toContain('"Next" up to the step "Paste the key"');
      expect(note.compareDocumentPosition(el('ol.instructions')) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
    });

    it("walks through Slack's current labels in short numbered steps, the text for Slack before the workspace, and names the older labels once", async () => {
      await open();
      await answerManifest();
      await toStep(1);

      const steps = [...host.querySelectorAll('ol.instructions > li')].map((item) => textOf(item));
      expect(steps.length).toBe(5);
      expect(steps[0]).toContain('Sign in to Slack in this browser first; otherwise the page shows only an empty sign-in page.');
      expect(steps[0]).toContain('click "Create New App"');
      expect(steps[1]).toBe(
        'In the window "Create new app", choose "Paste a manifest". You need neither the templates "AI agent" and "Starter app" nor the box for a coding agent.',
      );
      expect(steps[2]).toContain('Click the tab "YAML" (Slack first selects "JSON"). Delete the sample text there completely and paste this text instead.');
      expect(steps[2]).toContain('It tells Slack that the app is called "Distill (nur lesen)" and what it may read.');
      expect(steps[2]).toContain('Copy text');
      expect(steps[3]).toBe('Choose your workspace.');
      expect(steps[4]).toBe('Click "Create and Install". Slack creates the app and installs it in one go.');
      expect(textOf(el('.app-name-hint'))).toContain('for example to "Distill Server (nur lesen)"');
      expect(textOf(el('.older-flow'))).toBe(
        'If Slack shows "From a manifest" or "Create" instead, and then "Install to Workspace" and "Allow" under "OAuth & Permissions", it is the same way.',
      );
    });

    it('shows the text for Slack exactly, in a read-only field', async () => {
      await open();
      await answerManifest();
      await toStep(1);

      const field = el<HTMLTextAreaElement>('#slack-add-manifest');
      expect(field.value).toBe(MANIFEST);
      expect(field.readOnly).toBe(true);
    });

    it('shows text that looks like markup as text', async () => {
      await open();
      await answerManifest('<script>alert(1)</script>');
      await toStep(1);

      expect(el<HTMLTextAreaElement>('#slack-add-manifest').value).toBe('<script>alert(1)</script>');
      expect(host.querySelector('.modal-body script')).toBeNull();
    });

    it('says "Copied" only after the clipboard took exactly the text for Slack', async () => {
      const writeText = vi.fn(() => Promise.resolve());
      await withClipboard({ writeText }, async () => {
        await open();
        await answerManifest();
        await toStep(1);

        await click('#slack-add-copy');
        await flushPromises();

        expect(writeText).toHaveBeenCalledTimes(1);
        expect(writeText).toHaveBeenCalledWith(MANIFEST);
        expect(textOf(el('#slack-add-copy'))).toBe('Copied');
        expect(textOf(el('#slack-add-copy-status'))).toBe('Copied');
        expect(el('#slack-add-copy-status').getAttribute('role')).toBe('status');
      });
    });

    it('selects the text and says how to copy it by hand when the clipboard refuses, and never says "Copied"', async () => {
      await withClipboard({ writeText: () => Promise.reject(new Error('denied')) }, async () => {
        await open();
        await answerManifest();
        await toStep(1);

        await click('#slack-add-copy');
        await flushPromises();

        const field = el<HTMLTextAreaElement>('#slack-add-manifest');
        expect(textOf(el('.copy-failed'))).toContain('The text in the field is selected: press Ctrl+C');
        expect(textOf(el('#slack-add-copy'))).toBe('Copy text');
        expect(document.activeElement).toBe(field);
        expect(field.selectionStart).toBe(0);
        expect(field.selectionEnd).toBe(MANIFEST.length);
      });
    });

    it('selects the text and says how to copy it by hand when there is no clipboard', async () => {
      await withClipboard(undefined, async () => {
        await open();
        await answerManifest();
        await toStep(1);

        await click('#slack-add-copy');

        expect(el('.copy-failed')).not.toBeNull();
        expect(document.activeElement).toBe(el('#slack-add-manifest'));
      });
    });

    it('says that the text is loading, and offers to load it again when it failed', async () => {
      await open();
      await toStep(1);
      expect(statusText()).toBe('Loading the text for Slack …');

      http.expectOne({ method: 'GET', url: MANIFEST_URL }).flush(null, { status: 500, statusText: 'Server Error' });
      await settle(fixture);
      expect(textOf(el('#slack-add-error .manifest-failed'))).toBe('The text for Slack could not be loaded.');

      await click('#slack-add-manifest-reload');
      await answerManifest();

      expect(el<HTMLTextAreaElement>('#slack-add-manifest').value).toBe(MANIFEST);
      expect(alertText()).toBe('');
    });
  });

  describe('step 3: installing the app', () => {
    it('says where to click, that the settings page can stay white, and warns never to switch on Token Rotation', async () => {
      await open();
      await answerManifest();
      await toStep(2);

      expect(textOf(el('.step-count'))).toBe('Step 3 of 4');
      const steps = [...host.querySelectorAll('ol.instructions > li')].map((item) => textOf(item));
      expect(steps).toEqual([
        'Slack then shows a window for developers with steps for the "Slack CLI". Close it; you do not need to install anything. (If Slack shows "… is ready!" instead, click "Go to App Settings" there.)',
        'The page can stay white for one to two minutes. Do not reload, wait.',
        'If the app has to be approved first, Slack tells you. Then wait until it is approved and continue here.',
      ]);
      expect(textOf(el('.warning'))).toContain('Never switch on "Token Rotation"');
    });

    it('goes back one step only on a double click of "Back"', async () => {
      await open();
      await answerManifest();
      await toStep(2);

      el<HTMLButtonElement>('#slack-add-back').click();
      el<HTMLButtonElement>('#slack-add-back').click();
      await settle(fixture);

      expect(textOf(el('.step-count'))).toBe('Step 2 of 4');
    });

    it('goes back to step 2', async () => {
      await open();
      await answerManifest();
      await toStep(2);

      await click('#slack-add-back');

      expect(textOf(el('.step-count'))).toBe('Step 2 of 4');
    });
  });

  describe('step 4: the key', () => {
    it('says in two sentences where Slack shows the user key and how to copy it', async () => {
      await open();
      await toTokenStep();

      expect(textOf(el('#slack-add-token-where'))).toBe(
        'At Slack, in the app\'s settings, click "OAuth & Permissions" (or "Install App") on the left. Copy the "User OAuth Token" there (it starts with "xoxp-") with "Copy" and paste it here. Never take the "Bot User OAuth Token" (it starts with "xoxb-"). You need neither the keys under "Basic Information" nor an "App-Level Token": do not create one.',
      );
    });

    it('has an empty secret field of at most 800 characters that no password manager, spell checker or autocorrect takes', async () => {
      await open();
      await toTokenStep();

      expect(textOf(el('.step-count'))).toBe('Step 4 of 4');
      expect(tokenField().value).toBe('');
      expect(tokenField().type).toBe('password');
      expect(tokenField().getAttribute('autocomplete')).toBe('new-password');
      expect(tokenField().getAttribute('spellcheck')).toBe('false');
      expect(tokenField().getAttribute('autocapitalize')).toBe('off');
      expect(tokenField().getAttribute('maxlength')).toBe('800');
      expect(fixture.componentInstance.token()).toBe('');
      expect(el('#slack-add-token-toggle').getAttribute('aria-label')).toBe('Show key');
      expectPasswordManagerOptOut(host, true);
      expectUsernameHint(host, 'slack-token:');
    });

    it('names the show/hide button of the key in words', async () => {
      await open();
      await toTokenStep();

      await click('#slack-add-token-toggle');

      expect(tokenField().type).toBe('text');
      expect(el('#slack-add-token-toggle').getAttribute('aria-label')).toBe('Hide key');
    });

    it('never gives the hidden identity the name of the Distill owner', async () => {
      await open();
      await toTokenStep();
      typeInto(el<HTMLInputElement>('#slack-add-name'), 'owner');
      await settle(fixture);

      expectUsernameHint(host, 'slack-token:owner');
    });

    it('sends nothing for an empty key and says what is missing', async () => {
      await open();
      await toTokenStep();

      await save();

      http.expectNone({ method: 'POST', url: CREATE_URL });
      expect(alertText()).toBe('Paste the key.');
    });

    it('never sends a key that is not a user token, does not repeat it, and empties the field', async () => {
      await open();
      await toTokenStep();
      await typeToken('xoxb-1111-2222-bot');

      await save();

      http.expectNone({ method: 'POST', url: CREATE_URL });
      expect(alertText()).toContain('This is not a user key.');
      expect(alertText()).not.toContain('xoxb-1111-2222-bot');
      expect(tokenField().value).toBe('');
      expect(fixture.componentInstance.token()).toBe('');
    });

    it('never sends a key with a space inside, says to copy it again and never repeats it', async () => {
      await open();
      await toTokenStep();
      await typeToken('xoxp-1111-2222 3333-secret');

      await save();

      http.expectNone({ method: 'POST', url: CREATE_URL });
      expect(alertText()).toBe('The key contains spaces, line breaks or invisible characters. Copy it again from Slack.');
      expect(alertText()).not.toContain('3333-secret');
      expect(fixture.componentInstance.token()).toBe('');
    });

    it('empties the field before the answer, says that it checks, and sends name, key, mode and preview switch', async () => {
      await open();
      await toTokenStep();
      typeInto(el<HTMLInputElement>('#slack-add-name'), '  Team  ');
      await typeToken(`  ${TOKEN}  `);

      await save();

      expectEmptyToken();
      expect(statusText()).toBe('Distill is checking the key at Slack … this can take a few seconds.');
      expect(el<HTMLButtonElement>('#slack-add-save').disabled).toBe(true);
      expect(el<HTMLButtonElement>('#slack-add-back').disabled).toBe(true);
      expect(el<HTMLButtonElement>('#slack-add-cancel').disabled).toBe(true);
      expect(fixture.componentInstance.allowDismiss()).toBe(false);
      const request = createRequest();
      expect(request.request.body).toEqual({
        displayName: 'Team',
        userToken: TOKEN,
        processingMode: 'Distill',
        notifyPreviewEnabled: true,
        includeBotMessages: true,
      });
      request.flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it('offers the switch for messages from bots and apps, on by default, without the timing note', async () => {
      await open();
      await toTokenStep();

      const bots = el<HTMLInputElement>('#slack-add-bot-messages');
      expect(bots.checked).toBe(true);
      expect(bots.getAttribute('role')).toBe('switch');
      expect(bots.getAttribute('aria-describedby')).toBe('slack-add-bot-messages-hint');
      expect(textOf(el('label[for="slack-add-bot-messages"]'))).toBe('Also read messages from bots and apps');
      expect(el('#slack-add-bot-messages-timing')).toBeNull();
    });

    it('keeps the switch for messages from bots and apps in "only notify" and sends it switched off', async () => {
      await open();
      await toTokenStep();
      el<HTMLInputElement>('#slack-add-notify-only').click();
      await settle(fixture);
      expect(el<HTMLInputElement>('#slack-add-bot-messages').disabled).toBe(false);
      el<HTMLInputElement>('#slack-add-bot-messages').click();
      await typeToken();

      await save();

      const request = createRequest();
      expect(request.request.body).toEqual({
        displayName: '',
        userToken: TOKEN,
        processingMode: 'NotifyOnly',
        notifyPreviewEnabled: true,
        includeBotMessages: false,
      });
      request.flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it('sends the chosen mode and preview switch', async () => {
      await open();
      await toTokenStep();
      el<HTMLInputElement>('#slack-add-notify-only').click();
      el<HTMLInputElement>('#slack-add-preview').click();
      await typeToken();

      await save();

      const request = createRequest();
      expect(request.request.body).toEqual({
        displayName: '',
        userToken: TOKEN,
        processingMode: 'NotifyOnly',
        notifyPreviewEnabled: false,
        includeBotMessages: true,
      });
      request.flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it('freezes the key and the name while the key is checked, forgets a key typed meanwhile, and keeps the name that was sent', async () => {
      await open();
      await toTokenStep();
      typeInto(el<HTMLInputElement>('#slack-add-name'), 'Firma');
      await typeToken();

      await save();

      expect(tokenField().disabled).toBe(true);
      expect(el<HTMLInputElement>('#slack-add-name').disabled).toBe(true);
      fixture.componentInstance.token.set('xoxp-typed-meanwhile');
      fixture.componentInstance.setDisplayName('Changed meanwhile');
      createRequest().flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
      await settle(fixture);

      expect(fixture.componentInstance.token()).toBe('');
      expect(host.innerHTML).not.toContain('xoxp-typed-meanwhile');
      await click('#slack-add-finish');
      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 's-1', displayName: 'Firma' });
    });

    it('ignores a second send by the form (Enter) while the key is checked, also with a key typed again', async () => {
      await open();
      await toTokenStep();
      await typeToken();
      await save();

      fixture.componentInstance.token.set('xapp-typed-again');
      el<HTMLFormElement>('#slack-add-token-form').dispatchEvent(new Event('submit', { cancelable: true }));
      await settle(fixture);

      expect(alertText()).toBe('');
      expect(fixture.componentInstance.busy()).toBe(true);
      const requests = http.match({ method: 'POST', url: CREATE_URL });
      expect(requests.length).toBe(1);
      requests[0].flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it('sends only one request when the button is pressed twice', async () => {
      await open();
      await toTokenStep();
      await typeToken();

      await save();
      await save();

      const requests = http.match({ method: 'POST', url: CREATE_URL });
      expect(requests.length).toBe(1);
      requests[0].flush(CREATED, { status: 201, statusText: 'Created' });
      answerList();
    });

    it.each([
      [400, 'This is not a valid key. Copy it again in full, without spaces or line breaks; it starts with xoxp-.'],
      [413, 'That is too long for a key.'],
      [422, 'This Slack workspace with your Slack user already exists in Distill.'],
      [424, 'Slack does not accept this key.'],
      [502, 'Slack cannot be reached right now'],
      [500, 'That did not work. Please try again.'],
      [403, 'That did not work. Please try again.'],
    ])('says in plain words what the status %i means, without server text, and the field stays empty', async (status, text) => {
      await open();
      await toTokenStep();
      await typeToken();

      await save();
      createRequest().flush({ title: 'server text', detail: 'leaked detail' }, { status, statusText: 'Refused' });
      await settle(fixture);

      expect(tokenField().disabled).toBe(false);
      expect(el<HTMLInputElement>('#slack-add-name').disabled).toBe(false);
      expect(alertText()).toContain(text);
      expect(alertText()).not.toContain('server text');
      expect(alertText()).not.toContain('leaked detail');
      expectEmptyToken();
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(fixture.componentInstance.busy()).toBe(false);
    });

    it('says that Distill does not answer when the request gets no answer, and the field stays empty', async () => {
      await open();
      await toTokenStep();
      await typeToken();

      await save();
      createRequest().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('Distill does not answer');
      expectEmptyToken();
    });

    it('names only the missing permissions of a 412 that it knows, and what to do; the field stays empty', async () => {
      await open();
      await toTokenStep();
      await typeToken();

      await save();
      createRequest().flush({ missingScopes: ['search:read', '<b>x</b>', 'im:history'] }, { status: 412, statusText: 'Precondition Failed' });
      await settle(fixture);

      expect(alertText()).toContain('The app is missing these permissions: im:history, search:read.');
      expect(alertText()).toContain('"Reinstall to Workspace"');
      expect(alertText()).not.toContain('<b>x</b>');
      expectEmptyToken();
    });

    it('names no permission when a 412 lists only unknown names, and says to create the app again from the current text', async () => {
      await open();
      await toTokenStep();
      await typeToken();

      await save();
      createRequest().flush({ missingScopes: ['admin:everything', '<img src=x>'] }, { status: 412, statusText: 'Precondition Failed' });
      await settle(fixture);

      expect(alertText()).toBe(
        'The app is missing permissions Distill needs. Best create the app again with the current text for Slack: "Add account", "Slack", step 2. Then install it and copy its key.',
      );
      expect(alertText()).not.toContain('admin:everything');
      expect(host.querySelector('#slack-add-error img')).toBeNull();
      expectEmptyToken();
    });

    it('says how long to wait after a 429 with Retry-After, and "later" without it; the field stays empty', async () => {
      await open();
      await toTokenStep();
      await typeToken();
      await save();
      createRequest().flush(null, { status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '90' } });
      await settle(fixture);
      expect(alertText()).toBe('Slack is slowing down requests right now. Try again in 1 minute 30 seconds.');
      expectEmptyToken();

      await typeToken();
      await save();
      createRequest().flush(null, { status: 429, statusText: 'Too Many Requests' });
      await settle(fixture);

      expect(alertText()).toBe('Slack is slowing down requests right now. Try again later.');
      expectEmptyToken();
    });

    it('closes without a text when the session ended (401), is not busy any more, and the field is empty', async () => {
      await open();
      await toTokenStep();
      await typeToken();

      await save();
      createRequest().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(alertText()).toBe('');
      expect(fixture.componentInstance.token()).toBe('');
    });

    it('empties the field on the way back', async () => {
      await open();
      await toTokenStep();
      await typeToken();

      await click('#slack-add-back');

      expect(fixture.componentInstance.token()).toBe('');
    });

    it('empties the field on cancel and sends nothing', async () => {
      await open();
      await toTokenStep();
      await typeToken();

      await click('#slack-add-cancel');

      expect(fixture.componentInstance.token()).toBe('');
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone({ method: 'POST', url: CREATE_URL });
    });

    it('empties the field when the dialog is destroyed, which is what Esc and the backdrop do', async () => {
      await open();
      await toTokenStep();
      await typeToken();
      expect(fixture.componentInstance.token()).toBe(TOKEN);

      fixture.destroy();

      expect(fixture.componentInstance.token()).toBe('');
    });

    it('lets Esc close the dialog while nothing runs', async () => {
      await open();
      await toTokenStep();

      expect(fixture.componentInstance.allowDismiss()).toBe(true);
    });
  });

  describe('connected', () => {
    const connect = async (name = '', created: SlackAccountCreated = CREATED): Promise<void> => {
      await open();
      await toTokenStep();
      if (name !== '') typeInto(el<HTMLInputElement>('#slack-add-name'), name);
      await typeToken();
      await save();
      createRequest().flush(created, { status: 201, statusText: 'Created' });
      await settle(fixture);
    };

    it('names workspace, Slack user, workspace address, mode and the next pass, and reads the page list again', async () => {
      await connect();

      expect(textOf(el('.modal-body'))).toContain('Connected with "Team Muster" as "anna".');
      expect(textOf(el('.done-domain'))).toBe('Workspace address: team-muster.slack.com');
      expect(textOf(el('.done-mode'))).toBe('Distill summarises the messages of this account with AI.');
      expect(textOf(el('.modal-body'))).toContain(
        'Distill fetches at most 50 messages from the 7 days before connecting: the newest from the conversations and mentions it reaches first. It does not fetch the rest of that week. What arrives new from connecting on, Distill reads continuously, at most 50 messages per pass: direct messages, group messages, mentions and replies in threads it follows.',
      );
      expect(textOf(el('.modal-body'))).not.toContain('next pass');
      expect(el('.step-count')).toBeNull();
      expect(fixture.componentInstance.token()).toBe('');
      expect(host.innerHTML).not.toContain(TOKEN);
      http.expectOne({ method: 'GET', url: LIST_URL }).flush([]);
    });

    it('closes with the new account and the name of the workspace on "Done"', async () => {
      await connect();
      answerList();

      await click('#slack-add-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 's-1', displayName: 'Team Muster' });
    });

    it('closes with the typed name when one was given', async () => {
      await connect('Firma');
      answerList();

      await click('#slack-add-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 's-1', displayName: 'Firma' });
    });

    it('names the workspace by its address when Slack gave no name', async () => {
      await connect('', { ...CREATED, workspaceName: '' });
      answerList();

      expect(textOf(el('.modal-body'))).toContain('Connected with "team-muster.slack.com" as "anna".');
      await click('#slack-add-finish');
      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 's-1', displayName: 'team-muster.slack.com' });
    });

    it('names the workspace "Slack workspace" when neither a name nor an address came back', async () => {
      await connect('', { ...CREATED, workspaceName: '', workspaceDomain: '' });
      answerList();

      expect(textOf(el('.modal-body'))).toContain('Connected with "Slack workspace" as "anna".');
      expect(el('.done-domain')).toBeNull();
      await click('#slack-add-finish');
      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 's-1', displayName: null });
    });

    it('leaves out the user part when Slack gave no user name', async () => {
      await connect('', { ...CREATED, slackUserName: '' });
      answerList();

      expect(textOf(el('.modal-body .result-ok'))).toBe('Connected with "Team Muster".');
    });

    it('closes with the result instead of losing it when Esc is pressed on the last screen', async () => {
      await connect();
      answerList();

      expect(fixture.componentInstance.allowDismiss()).toBe(false);

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 's-1', displayName: 'Team Muster' });
      expect(activeModal.dismiss).not.toHaveBeenCalled();
    });

    it('shows the names Slack gave as plain text and never the key', async () => {
      await connect('', { ...CREATED, workspaceName: '<img src=x onerror=alert(1)>', slackUserName: '<b>anna</b>' });
      answerList();

      expect(textOf(el('.modal-body'))).toContain('Connected with "<img src=x onerror=alert(1)>" as "<b>anna</b>".');
      expect(host.querySelector('.modal-body img, .modal-body b')).toBeNull();
      expect(host.innerHTML).not.toContain(TOKEN);
    });
  });
});
