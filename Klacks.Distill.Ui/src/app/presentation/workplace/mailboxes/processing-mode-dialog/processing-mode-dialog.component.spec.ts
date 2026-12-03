// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ToastService } from '../../../toast/toast.service';
import { ProcessingModeDialogComponent } from './processing-mode-dialog.component';
import { ProcessingModeTarget } from './processing-mode-target.interface';

const PUT = '/api/source-accounts/s-1/processing-mode';
const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const TARGET: ProcessingModeTarget = {
  accountId: 's-1',
  displayName: 'Team Muster',
  kind: 'Slack',
  mode: 'NotifyOnly',
  notifyPreviewEnabled: false,
  includeBotMessages: true,
  aiAllowed: true,
};
const BOTS_ID = 'processing-mode-bot-messages';

describe('ProcessingModeDialogComponent', () => {
  let fixture: ComponentFixture<ProcessingModeDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let page: MailboxesPageService;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  const open = async (target: ProcessingModeTarget = TARGET): Promise<void> => {
    busyWhenLeaving = null;
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [ProcessingModeDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), MailboxesPageService, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    page = TestBed.inject(MailboxesPageService);
    fixture = TestBed.createComponent(ProcessingModeDialogComponent);
    fixture.componentInstance.configure(target);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const input = (id: string): HTMLInputElement => el<HTMLInputElement>(`#${id}`);
  const submit = async (): Promise<void> => {
    el<HTMLButtonElement>('#processing-mode-submit').click();
    await settle(fixture);
  };
  const put = (): TestRequest => http.expectOne({ method: 'PUT', url: PUT });
  const alertText = (): string => textOf(el('#processing-mode-error'));
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };
  const toastTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl);

  afterEach(() => http.verify({ ignoreCancelled: true }));

  it('names the account as plain text, says that the mode and the preview apply at once, and starts from the current settings', async () => {
    await open({ ...TARGET, displayName: '<b>Team</b>' });

    expect(textOf(el('.modal-title'))).toBe('Mode of "<b>Team</b>"');
    expect(el('.modal-title b')).toBeNull();
    expect(textOf(host)).toContain('The mode and the preview apply at once, also during a pass that is running.');
    expect(textOf(host)).toContain('Messages that Distill noted without AI stay excluded from the AI for good, also after a switch back to "Summarise with AI".');
    expect(textOf(el('.modal-body > p.hint'))).toContain('The mode and the preview apply at once');
    expect(textOf(el('.modal-body > p.hint'))).not.toContain('next pass');
    expect(input('processing-mode-notify-only').checked).toBe(true);
    expect(input('processing-mode-distill').checked).toBe(false);
    expect(input('processing-mode-preview').checked).toBe(false);
  });

  it.each(['Summarise', 'toString'])('starts on "Only notify" for a mode this UI does not know (%s)', async (mode) => {
    await open({ ...TARGET, mode: mode as ProcessingModeTarget['mode'] });

    expect(input('processing-mode-notify-only').checked).toBe(true);
    expect(input('processing-mode-distill').checked).toBe(false);
  });

  it('starts on "Summarise with AI" for an account in that mode', async () => {
    await open({ ...TARGET, mode: 'Distill' });

    expect(input('processing-mode-distill').checked).toBe(true);
  });

  it('has a status region and an alert region from the start', async () => {
    await open();

    expect(host.querySelector('#processing-mode-status[role="status"][aria-live="polite"]')).not.toBeNull();
    expect(host.querySelector('#processing-mode-error[role="alert"][aria-live="assertive"]')).not.toBeNull();
  });

  it('sends both values, says in a toast that they are saved and closes', async () => {
    await open();
    input('processing-mode-distill').click();
    input('processing-mode-preview').click();
    await settle(fixture);

    await submit();

    expect(textOf(el('#processing-mode-status'))).toBe('Saving …');
    expect(el<HTMLButtonElement>('#processing-mode-submit').disabled).toBe(true);
    expect(el<HTMLButtonElement>('#processing-mode-cancel').disabled).toBe(true);
    const request = put();
    expect(request.request.body).toEqual({ mode: 'Distill', notifyPreviewEnabled: true });
    request.flush(null, NO_CONTENT);
    http.expectOne({ method: 'GET', url: LIST }).flush([]);
    await settle(fixture);

    expect(toastTexts()).toEqual(['The mode of "Team Muster" is saved.']);
    expect(activeModal.close).toHaveBeenCalledWith(true);
    expect(busyWhenLeaving).toBe(false);
  });

  it('shows the stored switch for messages from bots and apps with both notes, in both modes', async () => {
    await open({ ...TARGET, includeBotMessages: false });

    expect(input(BOTS_ID).checked).toBe(false);
    expect(input(BOTS_ID).getAttribute('aria-describedby')).toBe(`${BOTS_ID}-hint ${BOTS_ID}-timing`);
    expect(textOf(el(`#${BOTS_ID}-timing`))).toBe(
      'Switching off takes effect at once. Switching on takes effect from the next pass; what bots wrote in the meantime, Distill does not fetch later.',
    );

    input('processing-mode-distill').click();
    await settle(fixture);

    expect(input(BOTS_ID)).not.toBeNull();
    expect(input(BOTS_ID).disabled).toBe(false);
  });

  it('sends the current mode with the changed switch for messages from bots and apps', async () => {
    await open();
    input(BOTS_ID).click();
    await settle(fixture);

    await submit();

    const request = put();
    expect(request.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: false, includeBotMessages: false });
    request.flush(null, NO_CONTENT);
    answerList();
  });

  it('leaves the switch for messages from bots and apps out when it was not changed', async () => {
    await open({ ...TARGET, includeBotMessages: false });
    input(BOTS_ID).click();
    input(BOTS_ID).click();
    await settle(fixture);

    await submit();

    const request = put();
    expect('includeBotMessages' in (request.request.body as object)).toBe(false);
    request.flush(null, NO_CONTENT);
    answerList();
  });

  it('has no switch for messages from bots and apps for a mail account, and never sends it', async () => {
    await open({ ...TARGET, kind: 'Imap', mode: 'Distill' });

    expect(input(BOTS_ID)).toBeNull();
    expect(textOf(host)).not.toContain('bots and apps');

    await submit();

    const request = put();
    expect('includeBotMessages' in (request.request.body as object)).toBe(false);
    request.flush(null, NO_CONTENT);
    answerList();
  });

  it('sends only one request when the button is pressed twice', async () => {
    await open();

    await submit();
    await submit();

    const requests = http.match({ method: 'PUT', url: PUT });
    expect(requests.length).toBe(1);
    requests[0].flush(null, NO_CONTENT);
    answerList();
  });

  it('offers no mode at all when this kind of account may not use AI, and sends "NotifyOnly"', async () => {
    await open({ ...TARGET, aiAllowed: false });

    expect(host.querySelector('#processing-mode-distill')).toBeNull();
    expect(host.querySelector('#processing-mode-notify-only')).toBeNull();
    expect(textOf(host)).toContain('Distill allows no AI for this kind of account.');

    input('processing-mode-preview').click();
    await settle(fixture);
    await submit();

    const request = put();
    expect(request.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: true });
    request.flush(null, NO_CONTENT);
    answerList();
  });

  describe('a Discourse account', () => {
    const DISCOURSE: ProcessingModeTarget = {
      accountId: 's-1',
      displayName: 'Anna im Forum',
      kind: 'Discourse',
      mode: 'Distill',
      notifyPreviewEnabled: true,
      includeBotMessages: true,
      aiAllowed: true,
    };

    it('offers both modes with the Discourse sentence about what goes to the AI, and never the Slack or Mastodon words', async () => {
      await open(DISCOURSE);

      expect(input('processing-mode-distill').checked).toBe(true);
      const hint = textOf(el('#processing-mode-distill-hint'));
      expect(hint).toContain('gets only the one post, without earlier ones');
      expect(hint).not.toContain('Slack');
      expect(hint).not.toContain('Mastodon');
      expect(input('processing-mode-notify-only').checked).toBe(false);
    });

    it('shows no bot switch, because a forum post has no bot flag', async () => {
      await open(DISCOURSE);

      expect(host.querySelector(`#${BOTS_ID}`)).toBeNull();
    });

    it('sends the mode and the preview switch only', async () => {
      await open(DISCOURSE);
      input('processing-mode-notify-only').click();
      await settle(fixture);
      await submit();

      const request = put();
      expect(request.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: true });
      request.flush(null, NO_CONTENT);
      answerList();
    });
  });

  describe('a Misskey account', () => {
    const MISSKEY: ProcessingModeTarget = {
      accountId: 's-1',
      displayName: 'Anna auf misskey.example',
      kind: 'Misskey',
      mode: 'Distill',
      notifyPreviewEnabled: true,
      includeBotMessages: true,
      aiAllowed: true,
    };

    it('offers both modes with the Misskey sentence about what goes to the AI, and never the Slack, Mastodon or forum words', async () => {
      await open(MISSKEY);

      const hint = textOf(el('#processing-mode-distill-hint'));
      expect(hint).toContain('gets only the one note or chat message, without earlier ones');
      expect(hint).toContain('A direct note and a chat message also go to your AI provider');
      expect(hint).not.toContain('Slack');
      expect(hint).not.toContain('Mastodon');
      expect(hint).not.toContain('forum');
    });

    it('shows the bot switch with the Misskey words and sends it only when it changed', async () => {
      await open(MISSKEY);

      expect(textOf(host.querySelector('.bot-messages-switch'))).toContain('accounts that Misskey marks as bots');
      input(BOTS_ID).click();
      await settle(fixture);
      await submit();

      const request = put();
      expect(request.request.body).toEqual({ mode: 'Distill', notifyPreviewEnabled: true, includeBotMessages: false });
      request.flush(null, NO_CONTENT);
      answerList();
    });
  });

  describe('a Mastodon account', () => {
    const MASTODON: ProcessingModeTarget = {
      accountId: 's-1',
      displayName: 'Anna auf mastodon.example',
      kind: 'Mastodon',
      mode: 'Distill',
      notifyPreviewEnabled: true,
      includeBotMessages: true,
      aiAllowed: true,
    };

    it('offers both modes with the Mastodon sentence about what goes to the AI, and never the Slack words', async () => {
      await open(MASTODON);

      expect(input('processing-mode-distill').checked).toBe(true);
      const hint = textOf(el('#processing-mode-distill-hint'));
      expect(hint).toContain('gets only the one message, without earlier ones');
      expect(hint).toContain('only the warning line for a post with a content warning');
      expect(hint).toContain('never the address of the sender, the name of your instance or any id');
      expect(hint).toContain('A direct message at Mastodon is not end-to-end encrypted, but in this mode it also goes to your AI provider.');
      expect(hint).not.toContain('Slack');
      expect(hint).not.toContain('three earlier messages');
      expect(input('processing-mode-notify-only').checked).toBe(false);
    });

    it('shows the bot switch with Mastodon words, in both modes', async () => {
      await open(MASTODON);

      expect(textOf(el(`#${BOTS_ID}-hint`))).toContain('accounts that Mastodon marks as bots');
      expect(textOf(el(`#${BOTS_ID}-hint`))).not.toContain('threads');
      expect(textOf(el(`#${BOTS_ID}-timing`))).toContain('is not promised');
    });

    it('sends the mode, the preview switch and a changed bot switch', async () => {
      await open(MASTODON);
      input('processing-mode-notify-only').click();
      input(BOTS_ID).click();
      await settle(fixture);
      await submit();

      const request = put();
      expect(request.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: true, includeBotMessages: false });
      request.flush(null, NO_CONTENT);
      answerList();
    });

    it('keeps the Slack sentence for a Slack account', async () => {
      await open(TARGET);

      expect(textOf(el('#processing-mode-distill-hint'))).toContain("never Slack's technical ids");
    });
  });

  describe('a Telegram account', () => {
    const TELEGRAM: ProcessingModeTarget = {
      accountId: 's-1',
      displayName: 'Mein Telegram',
      kind: 'Telegram',
      mode: 'NotifyOnly',
      notifyPreviewEnabled: true,
      includeBotMessages: true,
      aiAllowed: true,
    };
    const WARNING = '#processing-mode-telegram-warning';
    const CONFIRM = 'processing-mode-telegram-confirm';
    const submitButton = (): HTMLButtonElement => el<HTMLButtonElement>('#processing-mode-submit');

    it('offers the same choice as the other chat accounts, with the Telegram intro, sentence, preview and bot texts', async () => {
      await open(TELEGRAM);

      expect(input('processing-mode-distill')).not.toBeNull();
      expect(input('processing-mode-notify-only').checked).toBe(true);
      expect(input('processing-mode-distill').checked).toBe(false);
      expect(el('#processing-mode-no-ai')).toBeNull();
      expect(textOf(el('.modal-body > p.hint'))).toBe(
        'The mode, the preview and the bots apply to what Distill reads from now on. Messages that Distill noted without AI stay excluded from the AI for good, also after you switch AI on.',
      );
      const hint = textOf(el('#processing-mode-distill-hint'));
      expect(hint).toContain('gets the text of each new message, unchanged and without replacing names or numbers');
      expect(hint).toContain('and as context up to five earlier messages of a direct chat (also your own) or the message a group reply answers');
      expect(hint).toContain('Messages that Distill already made notes of before you switched this on never go to the AI, not even as context.');
      expect(hint).not.toContain('Slack');
      expect(textOf(el('#processing-mode-preview-hint'))).toContain('a Telegram note that Distill writes without AI shows at most 280 characters');
      expect(textOf(el(`#${BOTS_ID}-hint`))).toContain('private chats with bots');
      expect(textOf(el(`#${BOTS_ID}-timing`))).toBe(
        'The change applies to what Distill reads from now on. Whether Distill then still fetches what bots wrote while this was off is not promised.',
      );
      expect(textOf(host)).not.toContain('For now');
      expect(textOf(host)).not.toContain('threads');
    });

    it('shows no warning while the account stays on "Only notify"', async () => {
      await open(TELEGRAM);

      expect(el(WARNING)).toBeNull();
      expect(input(CONFIRM)).toBeNull();
      expect(submitButton().disabled).toBe(false);
    });

    it('shows the warning and an unticked confirmation when "Summarise with AI" is chosen, and the save button is off', async () => {
      await open(TELEGRAM);
      input('processing-mode-distill').click();
      await settle(fixture);

      expect(textOf(el(WARNING))).toBe(
        "Telegram's terms restrict using Telegram data for AI. If you switch this on, Distill sends the text of your new Telegram messages to the AI provider you chose, unchanged and without replacing names or numbers. With a direct message it also sends up to five earlier messages of that chat (from the other person and from you), with a reply in a group the message it answers. This is your decision for this account. You can switch it off again; that stops further sends, but what was already sent cannot be taken back. Messages that Distill already made notes of before you switched this on are never sent, not even as context.",
      );
      expect(el(WARNING).getAttribute('role')).toBe('note');
      expect(input(CONFIRM).checked).toBe(false);
      expect(input(CONFIRM).getAttribute('aria-describedby')).toBe('processing-mode-telegram-warning');
      expect(textOf(el(`label[for="${CONFIRM}"]`))).toBe('I have read and understood this.');
      expect(submitButton().disabled).toBe(true);
    });

    it('sends nothing without the confirmation, not even by submitting the form', async () => {
      await open(TELEGRAM);
      input('processing-mode-distill').click();
      await settle(fixture);

      el<HTMLFormElement>('form').dispatchEvent(new Event('submit', { cancelable: true }));
      await settle(fixture);

      http.expectNone({ method: 'PUT', url: PUT });
      expect(fixture.componentInstance.busy()).toBe(false);
    });

    it('sends "Distill" once the confirmation is ticked', async () => {
      await open(TELEGRAM);
      input('processing-mode-distill').click();
      await settle(fixture);
      input(CONFIRM).click();
      await settle(fixture);

      expect(submitButton().disabled).toBe(false);
      await submit();

      const request = put();
      expect(request.request.body).toEqual({ mode: 'Distill', notifyPreviewEnabled: true });
      request.flush(null, NO_CONTENT);
      answerList();
    });

    it('asks again when the user goes back to "Only notify" and chooses AI once more', async () => {
      await open(TELEGRAM);
      input('processing-mode-distill').click();
      await settle(fixture);
      input(CONFIRM).click();
      input('processing-mode-notify-only').click();
      await settle(fixture);

      expect(el(WARNING)).toBeNull();
      input('processing-mode-distill').click();
      await settle(fixture);

      expect(input(CONFIRM).checked).toBe(false);
      expect(submitButton().disabled).toBe(true);
    });

    it('sends "NotifyOnly" without a warning when an account in "Distill" is switched back', async () => {
      await open({ ...TELEGRAM, mode: 'Distill' });

      expect(input('processing-mode-distill').checked).toBe(true);
      expect(el(WARNING)).toBeNull();
      input('processing-mode-notify-only').click();
      await settle(fixture);

      expect(el(WARNING)).toBeNull();
      await submit();

      const request = put();
      expect(request.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: true });
      request.flush(null, NO_CONTENT);
      answerList();
    });

    it('asks for no confirmation to save a change of the bot switch of an account that already is in "Distill"', async () => {
      await open({ ...TELEGRAM, mode: 'Distill' });
      input(BOTS_ID).click();
      await settle(fixture);

      expect(el(WARNING)).toBeNull();
      await submit();

      const request = put();
      expect(request.request.body).toEqual({ mode: 'Distill', notifyPreviewEnabled: true, includeBotMessages: false });
      request.flush(null, NO_CONTENT);
      answerList();
    });

    it('sends the preview switch and a changed bot switch together with "NotifyOnly"', async () => {
      await open(TELEGRAM);
      input('processing-mode-preview').click();
      input(BOTS_ID).click();
      await settle(fixture);
      await submit();

      const request = put();
      expect(request.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: false, includeBotMessages: false });
      request.flush(null, NO_CONTENT);
      answerList();
    });

    it('offers no mode and sends "NotifyOnly" when the API reports that this account may not use AI', async () => {
      await open({ ...TELEGRAM, mode: 'Distill', aiAllowed: false });

      expect(host.querySelector('#processing-mode-distill')).toBeNull();
      expect(el(WARNING)).toBeNull();
      expect(textOf(el('#processing-mode-no-ai'))).toBe('Distill allows no AI for this kind of account. It stays on "Only notify".');
      await submit();

      const request = put();
      expect(request.request.body).toEqual({ mode: 'NotifyOnly', notifyPreviewEnabled: true });
      request.flush(null, NO_CONTENT);
      answerList();
    });
  });

  it.each([
    [409, 'Distill does not allow this setting for this account.'],
    [400, 'Distill could not accept this setting.'],
    [500, 'That did not work. Please try again.'],
  ])('says in plain words what the status %i means, without server text, and stays open', async (status, text) => {
    await open();

    await submit();
    put().flush({ title: 'server text', detail: 'leaked detail' }, { status, statusText: 'Refused' });
    answerList();
    await settle(fixture);

    expect(alertText()).toContain(text);
    expect(alertText()).not.toContain('server text');
    expect(alertText()).not.toContain('leaked detail');
    expect(activeModal.close).not.toHaveBeenCalled();
    expect(activeModal.dismiss).not.toHaveBeenCalled();
  });

  it('says that Distill does not answer when the request gets no answer', async () => {
    await open();

    await submit();
    put().error(new ProgressEvent('error'));
    await settle(fixture);

    expect(alertText()).toContain('Distill does not answer');
  });

  it('closes by itself when the account is gone, because the page says so', async () => {
    await open();

    await submit();
    put().flush(null, { status: 404, statusText: 'Not Found' });
    answerList();
    await settle(fixture);

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    expect(busyWhenLeaving).toBe(false);
    expect(page.actionErrorKey()).toBe('mailboxes.error.gone');
  });

  it('closes without a text when the session ended (401)', async () => {
    await open();

    await submit();
    put().flush(null, { status: 401, statusText: 'Unauthorized' });
    await settle(fixture);

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    expect(busyWhenLeaving).toBe(false);
    expect(alertText()).toBe('');
  });

  it('sends nothing on cancel', async () => {
    await open();

    el<HTMLButtonElement>('#processing-mode-cancel').click();
    await settle(fixture);

    expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    http.expectNone({ method: 'PUT', url: PUT });
  });

  it('stops the request when the dialog is destroyed while it saves', async () => {
    await open();
    await submit();
    const request = put();

    fixture.destroy();

    expect(request.cancelled).toBe(true);
  });
});
