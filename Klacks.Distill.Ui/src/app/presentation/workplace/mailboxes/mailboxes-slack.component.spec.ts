// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { SourceAccountSummary } from '../../../domain/models/mailboxes/source-account-summary.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { inModal, modalAccessibleName, noAnimationProvider, renderAll } from '../../../testing/real-modal.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { MailboxesComponent } from './mailboxes.component';

const LIST = '/api/source-accounts';
const NO_CONTENT = { status: 204, statusText: 'No Content' };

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
  ...overrides,
});

const mail = (overrides: Partial<SourceAccountSummary> = {}): SourceAccountSummary =>
  slack({ id: 'a-1', displayName: 'Privat', host: 'imap.example.org', userName: 'ich@example.org', folder: 'INBOX', authKind: 'Password', kind: 'Imap', ...overrides });

describe('MailboxesComponent: Slack accounts', () => {
  let fixture: ComponentFixture<MailboxesComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (accounts: readonly SourceAccountSummary[]): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [MailboxesComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), englishTranslation(), noAnimationProvider],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MailboxesComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    http.expectOne({ method: 'GET', url: LIST }).flush(accounts);
    await settle(fixture);
  };

  const rows = (): HTMLElement[] => Array.from(host.querySelectorAll('tbody tr.mailbox-row'));
  const cells = (row: HTMLElement): HTMLElement[] => Array.from(row.querySelectorAll('td'));
  const button = (row: HTMLElement, cssClass: string): HTMLButtonElement | null => row.querySelector(`button.${cssClass}`);
  const actions = (row: HTMLElement): string[] =>
    Array.from(row.querySelectorAll<HTMLButtonElement>('td.actions button')).map(
      (element) => Array.from(element.classList).find((name) => name.endsWith('-button')) ?? '',
    );
  const answerList = (accounts: readonly SourceAccountSummary[]): void => {
    http.match({ method: 'GET', url: LIST }).filter((request) => !request.cancelled).forEach((request) => request.flush(accounts));
  };

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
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

    it('says "only notify" for an account in that mode', async () => {
      await open([slack({ processingMode: 'NotifyOnly' })]);

      expect(textOf(cells(rows()[0])[2])).toContain('Mode: only notify');
    });

    it('leaves the workspace line out when the API gave no workspace address', async () => {
      await open([slack({ host: '' })]);

      expect(textOf(cells(rows()[0])[2])).toBe('Slack Mode: summarise with AI');
      expect(rows()[0].querySelector('.workspace')).toBeNull();
    });

    it('names the row by its workspace address when the display name is empty or the raw team id', async () => {
      await open([slack({ displayName: '' }), slack({ id: 's-2', displayName: 'T0123ABCD', host: 'other.slack.com' })]);

      expect(textOf(cells(rows()[0])[0])).toBe('team-muster.slack.com');
      expect(textOf(cells(rows()[1])[0])).toBe('other.slack.com');
      expect(host.textContent).not.toContain('T0123ABCD');
    });

    it('says "Slack workspace" when neither a name nor a workspace address is there, also in the labels of its buttons', async () => {
      await open([slack({ displayName: 'T0123ABCD', host: '' })]);

      const row = rows()[0];
      expect(textOf(cells(row)[0])).toBe('Slack workspace');
      expect(button(row, 'test-button')?.getAttribute('aria-label')).toBe('Check the connection of "Slack workspace"');
      expect(button(row, 'delete-button')?.getAttribute('aria-label')).toBe('Remove "Slack workspace" from Distill');
      expect(host.textContent).not.toContain('T0123ABCD');
    });

    it('offers only the connection test and delete, never a password or Microsoft action', async () => {
      await open([slack(), slack({ id: 's-2', needsSignIn: true, lastError: 'SignInRequired' }), slack({ id: 's-3', host: 'outlook.office365.com' })]);

      for (const row of rows()) {
        expect(actions(row)).toEqual(['test-button', 'delete-button']);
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

      expect(textOf(rows()[0].querySelector('[role="status"]'))).toBe('Connected. Distill can read what is addressed to you in Slack.');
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
      expect(actions(password)).toEqual(['test-button', 'password-button', 'delete-button']);
      expect(textOf(cells(microsoft)[2])).toBe('Mail with Microsoft');
      expect(actions(microsoft)).toEqual(['test-button', 'sign-in-button', 'delete-button']);
      expect(actions(onMicrosoftServer)).toEqual(['test-button', 'switch-microsoft-button', 'delete-button']);
    });

    it('keeps the display name of a mail account as it is', async () => {
      await open([mail({ displayName: 'T0123ABCD' })]);

      expect(textOf(cells(rows()[0])[0])).toBe('T0123ABCD');
    });
  });

  describe('deleting a Slack account', () => {
    it('says that the notes go, that nothing is deleted in Slack and where the app is removed, and deletes only after the confirmation', async () => {
      await open([slack()]);

      button(rows()[0], 'delete-button')?.click();
      await renderAll(fixture);

      const body = textOf(inModal('.modal-body'));
      expect(modalAccessibleName()).toBe('Remove the Slack account from Distill?');
      expect(body).toContain('"Team Muster" is removed from Distill, with all notes of this account.');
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
});
