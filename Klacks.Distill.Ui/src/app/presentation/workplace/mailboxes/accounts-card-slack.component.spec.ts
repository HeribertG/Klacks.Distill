// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { answerLinkedDeviceReads } from '../../../testing/linked-devices.testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal, NgbModalRef } from '@ng-bootstrap/ng-bootstrap';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf, typeInto } from '../../../testing/dom.testing';
import {
  inModal,
  modalAccessibleName,
  modalIsOpen,
  nextFrame,
  noAnimationProvider,
  pressEscapeInModal,
  renderAll,
} from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { AccountsCardComponent } from './accounts-card.component';
import { SlackTokenDialogComponent } from './slack-token-dialog/slack-token-dialog.component';

const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };
const SLACK_TOKEN = 'xoxp-1111-2222-3333-secret';

const slack = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary => ({
  id: 's-1',
  displayName: 'Team Muster',
  host: 'team-muster.slack.com',
  userName: 'anna',
  folder: '',
  isEnabled: true,
  lastSyncUtc: '2026-11-26T09:00:00Z',
  lastError: null,
  authKind: 'SlackUserToken',
  needsSignIn: false,
  kind: 'Slack',
  processingMode: 'Distill',
  aiAllowed: true,
  notifyPreviewEnabled: true,
  includeBotMessages: true,
  ...overrides,
});

const mail = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  slack({ id: 'a-1', displayName: 'Privat', host: 'imap.example.org', userName: 'ich@example.org', folder: 'INBOX', authKind: 'Password', kind: 'Imap', ...overrides });

describe('AccountsCardComponent: Slack accounts', () => {
  let fixture: ComponentFixture<AccountsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (accounts: readonly SourceAccountSummary[]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [AccountsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(AccountsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('li.mailbox-row'));
  const cells = (row: HTMLElement): HTMLElement[] =>
    ['.name', '.address', '.sign-in', '.last-sync', '.state-cell'].map((selector) => row.querySelector(selector) as HTMLElement);
  const button = (row: HTMLElement, cssClass: string): HTMLButtonElement | null => row.querySelector(`button.${cssClass}`);
  const actions = (row: HTMLElement): string[] =>
    Array.from(row.querySelectorAll<HTMLButtonElement>('.actions button')).map(
      (element) => Array.from(element.classList).find((name) => name.endsWith('-button')) ?? '',
    );
  const answerList = (accounts: readonly SourceAccountSummary[]): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush(accounts));
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      answerLinkedDeviceReads(http);
      http.verify({ ignoreCancelled: true });
    } finally {
      TestBed.resetTestingModule();
    }
  });

  describe('a Slack row', () => {
    it('shows the name, the Slack user name, "Slack" with the workspace address and the mode', async () => {
      await open([slack()]);

      const row = cells(rows()[0]);
      expect(textOf(row[0])).toBe('Team Muster');
      expect(textOf(row[1])).toBe('anna');
      expect(textOf(row[2]).startsWith('Slack ')).toBe(true);
      expect(textOf(row[2].querySelector('small.workspace'))).toBe('Workspace: team-muster.slack.com');
      expect(textOf(row[2].querySelector('small.mode'))).toBe('Mode: summarise with AI');
      expect(textOf(row[4])).toBe('OK');
    });

    it('says "without bots and apps" only when that switch is off, and never on a mail row', async () => {
      await open([slack(), slack({ id: 's-2', includeBotMessages: false }), mail({ includeBotMessages: false })]);

      const [on, off, mailRow] = rows().map((row) => cells(row)[2]);
      expect(on.querySelector('small.bots-off')).toBeNull();
      expect(textOf(on)).not.toContain('bots');
      expect(textOf(off.querySelector('small.bots-off'))).toBe('Without bots and apps');
      expect(mailRow.querySelector('small.bots-off')).toBeNull();
    });

    it('says "only notify" for an account in that mode', async () => {
      await open([slack({ processingMode: 'NotifyOnly' })]);

      expect(textOf(cells(rows()[0])[2])).toContain('Mode: only notify');
    });

    it.each(['Other', 'toString', '__proto__'])('says "mode unknown" for a mode this UI does not know (%s)', async (processingMode) => {
      await open([slack({ processingMode: processingMode as SourceAccountSummary['processingMode'] })]);

      expect(textOf(cells(rows()[0])[2].querySelector('small.mode'))).toBe('Mode: unknown');
    });

    it('leaves the workspace line out when the API gave no workspace address', async () => {
      await open([slack({ host: '' })]);

      expect(textOf(cells(rows()[0])[2])).toBe('Slack Mode: summarise with AI');
      expect(rows()[0].querySelector('.workspace')).toBeNull();
    });

    it('names the row by its workspace address when the display name is empty, and keeps a name in the shape of a team id when an address is there', async () => {
      await open([slack({ displayName: '' }), slack({ id: 's-2', displayName: 'TESTKONTO1', host: 'other.slack.com' })]);

      expect(textOf(cells(rows()[0])[0])).toBe('team-muster.slack.com');
      expect(textOf(cells(rows()[1])[0])).toBe('TESTKONTO1');
    });

    it('says "Slack workspace" when neither a name nor a workspace address is there, also in the labels of its buttons', async () => {
      await open([slack({ displayName: 'T0123ABCD', host: '' })]);

      const row = rows()[0];
      expect(textOf(cells(row)[0])).toBe('Slack workspace');
      expect(button(row, 'test-button')?.getAttribute('aria-label')).toBe('Check the connection of "Slack workspace"');
      expect(button(row, 'delete-button')?.getAttribute('aria-label')).toBe('Remove "Slack workspace" from Distill');
      expect(host.textContent).not.toContain('T0123ABCD');
    });

    it('offers the connection test, the key renewal, the mode change and delete, never a password or Microsoft action', async () => {
      await open([slack(), slack({ id: 's-2', needsSignIn: true, lastError: 'SignInRequired' }), slack({ id: 's-3', host: 'outlook.office365.com' })]);

      for (const row of rows()) {
        expect(actions(row)).toEqual(['test-button', 'renew-token-button', 'mode-button', 'appearance-button', 'delete-button']);
      }
      expect(textOf(cells(rows()[1])[2])).toContain('Slack');
      expect(textOf(cells(rows()[1])[2])).not.toContain('Mail with');
    });

    it('shows the result of a connection test in Slack words', async () => {
      await open([slack()]);

      button(rows()[0], 'test-button')?.click();
      await settle(fixture);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/s-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: null });
      answerList([slack()]);
      await settle(fixture);

      expect(textOf(rows()[0].querySelector('[role="status"]'))).toBe(
        'Connected. The key is valid, belongs to this workspace and to you, and the app has the permissions it needs.',
      );
    });

    it('says where the current text for Slack is when the app lacks a permission, and that the key is renewed with the key icon', async () => {
      await open([slack({ lastError: 'SlackMissingScope' })]);

      const state = textOf(cells(rows()[0])[4]);
      expect(state).toContain('in the settings, section "Accounts", plus icon ("Add account"), "Slack", step 2');
      expect(state).toContain('use the key icon of this account in the settings, section "Accounts"');
      expect(state).not.toContain('Install the app again and renew the key.');
    });

    it('says on the row of a refused key that it is renewed with the key icon', async () => {
      await open([slack({ lastError: 'SignInRequired' })]);

      expect(textOf(cells(rows()[0])[4])).toBe('Slack no longer accepts the key. Renew it with the key icon of this account in the settings, section "Accounts".');
    });

    it('shows names and the workspace address from outside as plain text', async () => {
      await open([slack({ displayName: '<b>Team</b>', userName: '<img src=x onerror=alert(1)>', host: '<i>x</i>.slack.com' })]);

      expect(textOf(cells(rows()[0])[0])).toBe('<b>Team</b>');
      expect(textOf(cells(rows()[0])[1])).toBe('<img src=x onerror=alert(1)>');
      expect(textOf(cells(rows()[0])[2])).toContain('<i>x</i>.slack.com');
      expect(host.querySelector('tbody b, tbody img, tbody i, tbody a')).toBeNull();
    });
  });

  describe('a mail row next to Slack rows', () => {
    it('keeps exactly its kind text and its actions', async () => {
      await open([
        mail(),
        mail({ id: 'm-1', displayName: 'Outlook', host: 'outlook.office365.com', userName: 'me@outlook.com', authKind: 'MicrosoftOAuth' }),
        mail({ id: 'a-2', displayName: 'Alt', host: 'outlook.office365.com', userName: 'alt@outlook.com' }),
        slack(),
      ]);

      const [password, microsoft, onMicrosoftServer] = rows();
      expect(textOf(cells(password)[2])).toBe('Mail with password Server: imap.example.org');
      expect(actions(password)).toEqual(['test-button', 'password-button', 'connection-button', 'appearance-button', 'delete-button']);
      expect(textOf(cells(microsoft)[2])).toBe('Mail with Microsoft');
      expect(actions(microsoft)).toEqual(['test-button', 'sign-in-button', 'open-links-button', 'appearance-button', 'delete-button']);
      expect(actions(onMicrosoftServer)).toEqual(['test-button', 'switch-microsoft-button', 'appearance-button', 'delete-button']);
    });

    it('keeps the display name of a mail account as it is', async () => {
      await open([mail({ displayName: 'T0123ABCD' })]);

      expect(textOf(cells(rows()[0])[0])).toBe('T0123ABCD');
    });
  });

  describe('renewing the key', () => {
    const openRenewal = async (row: HTMLElement): Promise<void> => {
      button(row, 'renew-token-button')?.click();
      await renderAll(fixture);
    };

    it('offers "Renew key" on a Slack row only, highlighted when Slack refused the key', async () => {
      await open([mail(), slack(), slack({ id: 's-2', displayName: 'Alt', needsSignIn: true, lastError: 'SignInRequired' })]);

      expect(button(rows()[0], 'renew-token-button')).toBeNull();
      const renew = button(rows()[1], 'renew-token-button') as HTMLButtonElement;
      expect(textOf(renew)).toBe('');
      expect(renew.getAttribute('title')).toBe('Renew the key of "Team Muster"');
      expect(renew.getAttribute('aria-label')).toBe('Renew the key of "Team Muster"');
      expect(renew.classList.contains('tone-attention')).toBe(false);
      expect(button(rows()[2], 'renew-token-button')?.classList.contains('tone-attention')).toBe(true);
    });

    it('names an account without a usable name by its workspace address or "Slack workspace", never by its raw team id', async () => {
      await open([slack({ displayName: '' }), slack({ id: 's-2', displayName: 'T0123ABCD', host: '' })]);

      expect(button(rows()[0], 'renew-token-button')?.getAttribute('aria-label')).toBe('Renew the key of "team-muster.slack.com"');
      expect(button(rows()[1], 'renew-token-button')?.getAttribute('aria-label')).toBe('Renew the key of "Slack workspace"');
      await openRenewal(rows()[0]);
      expect(modalAccessibleName()).toBe('Renew the key of "team-muster.slack.com"');
      expect(document.body.textContent).not.toContain('T0123ABCD');
    });

    it('opens the key dialog for the account, labelled by its title, with an empty field', async () => {
      await open([slack()]);

      await openRenewal(rows()[0]);

      expect(modalAccessibleName()).toBe('Renew the key of "Team Muster"');
      expect(inModal<HTMLInputElement>('#slack-token-input').value).toBe('');
    });

    it('stores a new key, then checks the connection like after a password change, and shows the account without the old state', async () => {
      await open([slack({ needsSignIn: true, lastError: 'SignInRequired' })]);
      await openRenewal(rows()[0]);

      typeInto(inModal<HTMLInputElement>('#slack-token-input'), SLACK_TOKEN);
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#slack-token-submit').click();
      await renderAll(fixture);
      http.expectOne({ method: 'PUT', url: '/api/slack-accounts/s-1/token' }).flush(null, NO_CONTENT);
      answerList([slack()]);
      await renderAll(fixture);
      await nextFrame();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/s-1/test' }).flush({ ok: true, kind: 'Connected', messageCount: null });
      answerList([slack()]);
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
      expect(textOf(cells(rows()[0])[4])).toContain('OK');
      expect(textOf(rows()[0].querySelector('[role="status"]'))).toBe(
        'Connected. The key is valid, belongs to this workspace and to you, and the app has the permissions it needs.',
      );
      expect(document.body.innerHTML).not.toContain(SLACK_TOKEN);
    });

    it('says in the row that the new key is stored when the check that follows fails', async () => {
      await open([slack()]);
      await openRenewal(rows()[0]);

      typeInto(inModal<HTMLInputElement>('#slack-token-input'), SLACK_TOKEN);
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#slack-token-submit').click();
      await renderAll(fixture);
      http.expectOne({ method: 'PUT', url: '/api/slack-accounts/s-1/token' }).flush(null, NO_CONTENT);
      answerList([slack()]);
      await renderAll(fixture);
      await nextFrame();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/s-1/test' }).flush({ ok: false, kind: 'Failed', messageCount: null });
      answerList([slack()]);
      await renderAll(fixture);

      const status = textOf(rows()[0].querySelector('[role="status"]'));
      expect(status.startsWith('The new key is stored, but the connection check did not work:')).toBe(true);

      button(rows()[0], 'test-button')?.click();
      await renderAll(fixture);
      http.expectOne({ method: 'POST', url: '/api/source-accounts/s-1/test' }).flush({ ok: false, kind: 'Failed', messageCount: null });
      answerList([slack()]);
      await renderAll(fixture);

      expect(textOf(rows()[0].querySelector('[role="status"]'))).not.toContain('The new key is stored');
    });

    it('does not close with Esc while the key is checked', async () => {
      await open([slack()]);
      await openRenewal(rows()[0]);
      typeInto(inModal<HTMLInputElement>('#slack-token-input'), SLACK_TOKEN);
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#slack-token-submit').click();
      await renderAll(fixture);

      await pressEscapeInModal(fixture);
      expect(modalIsOpen()).toBe(true);

      http.expectOne({ method: 'PUT', url: '/api/slack-accounts/s-1/token' }).flush(null, { status: 424, statusText: 'Failed Dependency' });
      await renderAll(fixture);
      await pressEscapeInModal(fixture);
      expect(modalIsOpen()).toBe(false);
      answerList([slack()]);
    });

    it('closes the key dialog, stops the request and empties the field when the page ends while the key is checked', async () => {
      await open([slack()]);
      let refs: NgbModalRef[] = [];
      const subscription = TestBed.inject(NgbModal).activeInstances.subscribe((instances) => (refs = instances));
      await openRenewal(rows()[0]);
      subscription.unsubscribe();
      const dialog = refs[refs.length - 1].componentInstance as SlackTokenDialogComponent;
      typeInto(inModal<HTMLInputElement>('#slack-token-input'), SLACK_TOKEN);
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#slack-token-submit').click();
      await renderAll(fixture);
      const request = http.expectOne({ method: 'PUT', url: '/api/slack-accounts/s-1/token' });

      fixture.destroy();
      await nextFrame();
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
      expect(request.cancelled).toBe(true);
      expect(dialog.token()).toBe('');
      expect(document.body.innerHTML).not.toContain(SLACK_TOKEN);
    });
  });

  describe('changing the mode', () => {
    it('offers "Change mode" on a Slack row only', async () => {
      await open([mail(), slack()]);

      expect(button(rows()[0], 'mode-button')).toBeNull();
      const mode = button(rows()[1], 'mode-button') as HTMLButtonElement;
      expect(textOf(mode)).toBe('');
      expect(mode.getAttribute('title')).toBe('Change the mode of "Team Muster"');
      expect(mode.getAttribute('aria-label')).toBe('Change the mode of "Team Muster"');
    });

    it('shows the icon of each account next to its name, the default of its kind when it has none', async () => {
      await open([mail(), slack({ iconKey: 'network-forum' })]);

      expect(rows()[0].querySelector('app-account-icon svg')?.getAttribute('data-icon')).toBe('mail-envelope');
      expect(rows()[1].querySelector('app-account-icon svg')?.getAttribute('data-icon')).toBe('network-forum');
    });

    it('renames an account and changes its icon in the "Edit" dialog, then shows the list as the server answers it', async () => {
      await open([slack()]);
      const edit = button(rows()[0], 'appearance-button') as HTMLButtonElement;
      expect(textOf(edit)).toBe('');
      expect(edit.getAttribute('title')).toBe('Edit the name and the icon of "Team Muster"');
      expect(edit.getAttribute('aria-label')).toBe('Edit the name and the icon of "Team Muster"');

      edit.click();
      await renderAll(fixture);
      expect(modalAccessibleName()).toBe('Edit "Team Muster"');
      const name = inModal<HTMLInputElement>('#account-appearance-name');
      name.value = 'Firma';
      name.dispatchEvent(new Event('input'));
      inModal<HTMLInputElement>('#account-appearance-icon-chat-smile').click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#account-appearance-submit').click();
      await renderAll(fixture);
      http.expectOne({ method: 'PUT', url: '/api/source-accounts/s-1/display-name' }).flush(null, NO_CONTENT);
      await renderAll(fixture);
      http.expectOne({ method: 'PUT', url: '/api/source-accounts/s-1/icon' }).flush(null, NO_CONTENT);
      answerList([slack({ displayName: 'Firma', iconKey: 'chat-smile' })]);
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
      expect(textOf(cells(rows()[0])[0])).toBe('Firma');
      expect(rows()[0].querySelector('app-account-icon svg')?.getAttribute('data-icon')).toBe('chat-smile');
    });

    it('opens the mode dialog preset to what the API reports, and shows the new mode in the row after saving', async () => {
      await open([slack({ processingMode: 'Distill', notifyPreviewEnabled: true, includeBotMessages: false })]);

      button(rows()[0], 'mode-button')?.click();
      await renderAll(fixture);
      expect(modalAccessibleName()).toBe('Mode of "Team Muster"');
      expect(inModal<HTMLInputElement>('#processing-mode-distill').checked).toBe(true);
      expect(inModal<HTMLInputElement>('#processing-mode-preview').checked).toBe(true);
      expect(inModal<HTMLInputElement>('#processing-mode-bot-messages').checked).toBe(false);

      inModal<HTMLInputElement>('#processing-mode-notify-only').click();
      await renderAll(fixture);
      inModal<HTMLButtonElement>('#processing-mode-submit').click();
      await renderAll(fixture);
      http.expectOne({ method: 'PUT', url: '/api/source-accounts/s-1/processing-mode' }).flush(null, NO_CONTENT);
      answerList([slack({ processingMode: 'NotifyOnly' })]);
      await renderAll(fixture);

      expect(modalIsOpen()).toBe(false);
      expect(textOf(cells(rows()[0])[2])).toContain('Mode: only notify');
    });

    it('names an account without a name by its workspace address', async () => {
      await open([slack({ displayName: '' })]);

      expect(button(rows()[0], 'mode-button')?.getAttribute('aria-label')).toBe('Change the mode of "team-muster.slack.com"');
      button(rows()[0], 'mode-button')?.click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Mode of "team-muster.slack.com"');
    });
  });

  describe('deleting a Slack account', () => {
    it('says that the notes go, that nothing is deleted in Slack and where the app is removed, and deletes only after the confirmation', async () => {
      await open([slack()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      const body = textOf(inModal('.modal-body'));
      expect(modalAccessibleName()).toBe('Remove the Slack account from Distill?');
      expect(body).toContain(
        '"Team Muster" is removed from Distill, with all notes, all given-up and still waiting messages and the reading position of this account.',
      );
      expect(body).toContain('Nothing is deleted in Slack');
      expect(body).toContain('api.slack.com/apps');
      expect(inModal('.modal-body a')).toBeNull();
      http.expectNone({ method: 'DELETE', url: '/api/source-accounts/s-1' });

      inModal<HTMLButtonElement>('.modal-footer .btn-danger').click();
      await renderAll(fixture);
      http.expectOne({ method: 'DELETE', url: '/api/source-accounts/s-1' }).flush(null, NO_CONTENT);
      answerList([]);
      await renderAll(fixture);

      expect(rows()).toHaveLength(0);
    });

    it('names an account without a name "Slack workspace" in the question', async () => {
      await open([slack({ displayName: '', host: '' })]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      expect(textOf(inModal('.modal-body'))).toContain('"Slack workspace" is removed from Distill');
    });

    it('keeps the mailbox text for a mail account', async () => {
      await open([mail()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      expect(modalAccessibleName()).toBe('Remove the mailbox from Distill?');
    });
  });

  describe('an account of a kind this UI does not know', () => {
    const unknown = (): SourceAccountSummary =>
      mail({ id: 'x-1', displayName: 'Neu', host: 'outlook.office365.com', kind: 'Teams' as SourceAccountSummary['kind'], authKind: 'Password' });

    it('offers only the connection test and delete, and names its kind neutrally', async () => {
      await open([unknown()]);

      const row = rows()[0];
      expect(actions(row)).toEqual(['test-button', 'appearance-button', 'delete-button']);
      expect(textOf(cells(row)[2])).toBe('Unknown kind of account');
    });

    it('asks with a neutral text before it deletes, without a word about mail or Slack', async () => {
      await open([unknown()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      const body = textOf(inModal('.modal-body'));
      expect(modalAccessibleName()).toBe('Remove from Distill');
      expect(body).toBe(
        '"Neu" is removed from Distill, together with all notes and all other entries of this account. This cannot be undone in Distill. Distill deletes or changes nothing at the account itself.',
      );
    });
  });
});
