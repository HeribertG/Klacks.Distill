// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpInterceptorFn, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { MailboxProposal } from '../../../../domain/models/mailboxes/mailbox-proposal.interface';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { EndablePage } from '../../../../testing/endable-page.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../../testing/username-hint.testing';
import { MailboxAddDialogComponent } from './mailbox-add-dialog.component';

const PROPOSAL_URL = '/api/mailbox-settings/proposal';
const CREATE_URL = '/api/source-accounts';
const LIST_URL = '/api/source-accounts';
const NEW_ID = '7f0c2d3e-0000-4000-8000-000000000001';
const TEST_URL = `/api/source-accounts/${NEW_ID}/test`;
const SECRET = 'hunter2-mailbox-secret';

let passwordWhenCreateLeaves: string | null = null;
let readPassword: () => string = () => '';
const recordPasswordOnCreate: HttpInterceptorFn = (request, next) => {
  if (request.method === 'POST' && request.url === CREATE_URL) passwordWhenCreateLeaves = readPassword();
  return next(request);
};

const proposalOf = (overrides: Partial<MailboxProposal> = {}): MailboxProposal => ({
  address: 'name@hostpoint.ch',
  domain: 'hostpoint.ch',
  kind: 'Imap',
  source: 'KnownProvider',
  providerName: 'Hostpoint',
  host: 'imap.mail.hostpoint.ch',
  port: 993,
  useSsl: true,
  userName: 'name@hostpoint.ch',
  appPasswordLikely: false,
  microsoftSignInConfigured: true,
  ...overrides,
});

const MICROSOFT = proposalOf({
  address: 'me@outlook.com',
  domain: 'outlook.com',
  kind: 'Microsoft',
  providerName: 'Outlook.com',
  host: null,
  port: null,
  useSsl: null,
  userName: 'me@outlook.com',
});

describe('MailboxAddDialogComponent', () => {
  let fixture: ComponentFixture<MailboxAddDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let page: EndablePage;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let busyWhenLeaving: boolean | null;

  beforeEach(async () => {
    busyWhenLeaving = null;
    page = new EndablePage();
    const leave = (): void => {
      busyWhenLeaving = fixture.componentInstance.busy();
    };
    activeModal = { close: vi.fn(leave), dismiss: vi.fn(leave) };
    TestBed.configureTestingModule({
      imports: [MailboxAddDialogComponent],
      providers: [provideHttpClient(withInterceptors([recordPasswordOnCreate])), provideHttpClientTesting(), page.provider, { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(MailboxAddDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    passwordWhenCreateLeaves = null;
    readPassword = () => fixture.componentInstance.password();
    await settle(fixture);
  });

  afterEach(() => http.verify({ ignoreCancelled: true }));

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const click = async (selector: string): Promise<void> => {
    el<HTMLButtonElement>(selector).click();
    await settle(fixture);
  };
  const type = async (selector: string, value: string): Promise<void> => {
    typeInto(el<HTMLInputElement>(selector), value);
    await settle(fixture);
  };
  const alertText = (): string => textOf(el('#mailbox-add-error'));
  const statusText = (): string => textOf(el('#mailbox-add-status'));
  const passwordField = (): HTMLInputElement | null => host.querySelector('#mailbox-add-password');
  const proposalRequest = (): TestRequest => http.expectOne({ method: 'POST', url: PROPOSAL_URL });
  const answerList = (): void => {
    http.match({ method: 'GET', url: LIST_URL }).filter((request) => !request.cancelled).forEach((request) => request.flush([]));
  };

  const toServerStep = async (proposal: MailboxProposal = proposalOf(), name = ''): Promise<void> => {
    await type('#mailbox-add-address', ` ${proposal.address} `);
    if (name !== '') await type('#mailbox-add-name', name);
    await click('#mailbox-add-next');
    proposalRequest().flush(proposal);
    await settle(fixture);
  };
  const toPasswordStep = async (proposal: MailboxProposal = proposalOf()): Promise<void> => {
    await toServerStep(proposal);
    await click('#mailbox-add-server-next');
  };
  const typePassword = async (value = SECRET): Promise<void> => {
    typeInto(passwordField() as HTMLInputElement, value);
    await settle(fixture);
  };
  const createMailbox = async (): Promise<TestRequest> => {
    await toPasswordStep();
    await typePassword();
    await click('#mailbox-add-save');
    return http.expectOne({ method: 'POST', url: CREATE_URL });
  };

  describe('focus between steps', () => {
    it('puts the focus into the field of the new step, so Esc and Tab keep working after Enter or Back', async () => {
      await toServerStep();

      expect(document.activeElement).toBe(el('#mailbox-add-host'));

      await click('#mailbox-add-back');

      expect(document.activeElement).toBe(el('#mailbox-add-address'));
    });
  });

  describe('the address step', () => {
    it('asks for the address and a name, says the proposal stays inside Distill, and has live regions from the start', () => {
      expect(textOf(el('.modal-title'))).toBe('Add mailbox');
      expect(el('#mailbox-add-address')).not.toBeNull();
      expect(el('#mailbox-add-name')).not.toBeNull();
      expect(textOf(host)).toContain('The address stays in Distill.');
      expect(textOf(host)).toContain('the address itself never leaves Distill');
      expect(el('#mailbox-add-error').getAttribute('role')).toBe('alert');
      expect(el('#mailbox-add-status').getAttribute('aria-live')).toBe('polite');
      expect(passwordField()).toBeNull();
    });

    it('sends nothing for an address without @ and says what is wrong', async () => {
      await type('#mailbox-add-address', 'name.hostpoint.ch');

      await click('#mailbox-add-next');

      http.expectNone(PROPOSAL_URL);
      expect(alertText()).toBe('That does not look like a mail address (example: name@example.com).');
    });

    it('sends the address trimmed and says that it is looking', async () => {
      await type('#mailbox-add-address', ' name@hostpoint.ch ');

      await click('#mailbox-add-next');

      const request = proposalRequest();
      expect(request.request.body).toEqual({ address: 'name@hostpoint.ch' });
      expect(statusText()).toBe('Distill is looking for the matching mail server …');
      expect(el<HTMLButtonElement>('#mailbox-add-next').disabled).toBe(true);
      request.flush(proposalOf());
    });

    it('names an address the API refuses', async () => {
      await type('#mailbox-add-address', 'name@hostpoint.ch');
      await click('#mailbox-add-next');

      proposalRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('That does not look like a mail address');
      expect(el('#mailbox-add-address')).not.toBeNull();
    });
  });

  describe('a mailbox Distill cannot read', () => {
    const PROTON = proposalOf({
      address: 'me@proton.me',
      domain: 'proton.me',
      kind: 'Unsupported',
      providerName: 'Proton Mail',
      host: null,
      port: null,
      useSsl: null,
      userName: 'me@proton.me',
    });

    it('stays on the address step and says why in a note, not as an error', async () => {
      await type('#mailbox-add-address', 'me@proton.me');
      await click('#mailbox-add-next');
      proposalRequest().flush(PROTON);
      await settle(fixture);

      expect(el('#mailbox-add-address')).not.toBeNull();
      expect(el('#mailbox-add-host')).toBeNull();
      expect(textOf(el('#mailbox-add-unsupported'))).toContain('Proton Mail lets mail programs in only through Proton Mail Bridge');
      expect(el('#mailbox-add-unsupported').closest('[role="status"]')).not.toBeNull();
      expect(alertText()).toBe('');
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(activeModal.dismiss).not.toHaveBeenCalled();
    });

    it('takes the note away as soon as the address is edited', async () => {
      await type('#mailbox-add-address', 'me@proton.me');
      await click('#mailbox-add-next');
      proposalRequest().flush(PROTON);
      await settle(fixture);

      await type('#mailbox-add-address', 'me@example.org');

      expect(el('#mailbox-add-unsupported')).toBeNull();
    });
  });

  describe('a Microsoft address', () => {
    it('hands a Microsoft mailbox back to the page; the name is the address when none was typed', async () => {
      await type('#mailbox-add-address', ' me@outlook.com ');
      await click('#mailbox-add-next');
      proposalRequest().flush(MICROSOFT);
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ outcome: 'microsoft', displayName: 'me@outlook.com', mailboxAddress: 'me@outlook.com' });
      expect(busyWhenLeaving).toBe(false);
    });

    it('takes the typed name', async () => {
      await type('#mailbox-add-address', 'me@outlook.com');
      await type('#mailbox-add-name', '  Privat ');
      await click('#mailbox-add-next');
      proposalRequest().flush(MICROSOFT);
      await settle(fixture);

      expect(activeModal.close).toHaveBeenCalledWith({ outcome: 'microsoft', displayName: 'Privat', mailboxAddress: 'me@outlook.com' });
    });

    it('says right away that the Microsoft sign-in is not set up, and stays open', async () => {
      await type('#mailbox-add-address', 'me@outlook.com');
      await click('#mailbox-add-next');
      proposalRequest().flush({ ...MICROSOFT, microsoftSignInConfigured: false });
      await settle(fixture);

      expect(alertText()).toContain('The Microsoft sign-in is switched off on this installation');
      expect(alertText()).toContain('Settings › Accounts › "Advanced"');
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(activeModal.dismiss).not.toHaveBeenCalled();
    });
  });

  describe('the server step', () => {
    it('shows a known provider with the filled-in server, the address and its domain, and no password field yet', async () => {
      await toServerStep();

      expect(textOf(el('.proposal-source'))).toBe('Known provider: Hostpoint. The details are filled in; please check them.');
      expect(textOf(el('.proposal-domain'))).toBe('Mail address: name@hostpoint.ch (domain: hostpoint.ch)');
      expect(el<HTMLInputElement>('#mailbox-add-host').value).toBe('imap.mail.hostpoint.ch');
      expect(el<HTMLInputElement>('#mailbox-add-port').value).toBe('993');
      expect(el<HTMLInputElement>('#mailbox-add-encryption-implicit').checked).toBe(true);
      expect(el<HTMLInputElement>('#mailbox-add-encryption-starttls').checked).toBe(false);
      expect(el<HTMLInputElement>('#mailbox-add-user').value).toBe('name@hostpoint.ch');
      expect(passwordField()).toBeNull();
      expect(host.querySelector('input[type="password"]')).toBeNull();
    });

    it('names a provider recognised from the mail exchanger (MX) records of the domain, and asks to check the details', async () => {
      await toServerStep(proposalOf({ address: 'me@kleinfirma.ch', domain: 'kleinfirma.ch', source: 'MailExchanger', providerName: 'Hostpoint' }));

      expect(textOf(el('.proposal-source'))).toBe(
        'Distill recognised Hostpoint from the mail records (MX) of your domain. Please check the details anyway.',
      );
      expect(el<HTMLInputElement>('#mailbox-add-host').value).toBe('imap.mail.hostpoint.ch');
    });

    it('shows a derived server as a guess that can be corrected, and names a wrong server as the most frequent cause', async () => {
      await toServerStep(proposalOf({ address: 'me@kleinfirma.ch', domain: 'kleinfirma.ch', source: 'Derived', providerName: null, host: 'imap.kleinfirma.ch' }));

      expect(textOf(el('.proposal-source'))).toContain('Guess:');
      expect(textOf(el('.proposal-source'))).toContain('only a guess');
      expect(textOf(el('.proposal-source'))).toContain('server not reachable');
      expect(el<HTMLInputElement>('#mailbox-add-host').readOnly).toBe(false);
      expect(el<HTMLInputElement>('#mailbox-add-host').disabled).toBe(false);
    });

    it('shows the domain the API read, and warns about a look-alike domain', async () => {
      await toServerStep(proposalOf({ address: 'me@gооgle.com', domain: 'xn--ggle-55da.com', source: 'Derived', providerName: null, host: 'imap.xn--ggle-55da.com' }));

      expect(textOf(el('.proposal-domain'))).toContain('domain: xn--ggle-55da.com');
      expect(textOf(el('.domain-warning'))).toContain('fraudsters use characters that look like normal letters');
    });

    it('shows no domain warning for a plain domain', async () => {
      await toServerStep();

      expect(el('.domain-warning')).toBeNull();
    });

    it('refuses an empty port and a port over 65535 and stays on the server step without a password field', async () => {
      await toServerStep();

      await type('#mailbox-add-port', '');
      await click('#mailbox-add-server-next');
      expect(alertText()).toBe('The port is a whole number between 1 and 65535 (usual: 993).');
      expect(passwordField()).toBeNull();

      await type('#mailbox-add-port', '70000');
      await click('#mailbox-add-server-next');
      expect(alertText()).toBe('The port is a whole number between 1 and 65535 (usual: 993).');
      expect(passwordField()).toBeNull();
      http.expectNone(CREATE_URL);
    });

    it('refuses a host with https:// in it', async () => {
      await toServerStep();

      await type('#mailbox-add-host', 'https://imap.mail.hostpoint.ch');
      await click('#mailbox-add-server-next');

      expect(alertText()).toContain('Enter only the name of the mail server');
      expect(passwordField()).toBeNull();
    });

    it('lets a user name field never be filled with the saved Distill sign-in', async () => {
      await toServerStep();

      expect(el('#mailbox-add-user').getAttribute('autocomplete')).toBe('off');
      expect(host.querySelector('input[autocomplete="username"], input[autocomplete="current-password"], input[name="username"]')).toBeNull();
      expect(host.querySelector('app-username-hint')).toBeNull();
    });

    it('goes back to the address step', async () => {
      await toServerStep();

      await click('#mailbox-add-back');

      expect(el('#mailbox-add-address')).not.toBeNull();
    });

    it('hands the mailbox to the Microsoft sign-in when the owner says it is on Microsoft 365', async () => {
      await toServerStep(proposalOf({ address: 'me@firma.ch', domain: 'firma.ch', source: 'Derived', providerName: null }), 'Firma');

      await click('#mailbox-add-microsoft-365');

      expect(activeModal.close).toHaveBeenCalledWith({ outcome: 'microsoft', displayName: 'Firma', mailboxAddress: 'me@firma.ch' });
    });

    it('does not warn about the Microsoft sign-in for an ordinary address, even when it is not set up', async () => {
      await toServerStep(proposalOf({ microsoftSignInConfigured: false }));

      expect(el('.microsoft-note')).toBeNull();
      expect(textOf(el('#mailbox-add-error'))).toBe('');
    });

    it('says why the Microsoft 365 way does not work when it is chosen but not set up, and stays', async () => {
      await toServerStep(proposalOf({ microsoftSignInConfigured: false }));

      await click('#mailbox-add-microsoft-365');

      expect(textOf(el('.microsoft-note'))).toContain('Settings › Accounts › "Advanced"');
      expect(activeModal.close).not.toHaveBeenCalled();
    });
  });

  describe('the choice of the encryption', () => {
    const radio = (id: string): HTMLInputElement => el<HTMLInputElement>(`#mailbox-add-encryption-${id}`);
    const port = (): string => el<HTMLInputElement>('#mailbox-add-port').value;
    const choose = async (id: string): Promise<void> => {
      radio(id).click();
      await settle(fixture);
    };

    it('offers the two encrypted ways in plain words with one explaining sentence, and no way without encryption', async () => {
      await toServerStep();

      expect(textOf(el('#mailbox-add-server-form legend'))).toBe('Encryption');
      expect(textOf(host.querySelector('label[for="mailbox-add-encryption-implicit"]'))).toBe('Encrypted from the start (usual, port 993)');
      expect(textOf(host.querySelector('label[for="mailbox-add-encryption-starttls"]'))).toBe(
        'Encryption is negotiated when connecting (STARTTLS, usually port 143)',
      );
      expect(textOf(el('#mailbox-add-encryption-hint'))).toBe(
        'Both choices are encrypted and differ only in when the encryption starts; your provider names the right one, and the filled-in choice is usually correct.',
      );
      expect(host.querySelectorAll('input[name="mailbox-encryption"]').length).toBe(2);
      expect(el('#mailbox-add-ssl')).toBeNull();
      expect(radio('implicit').getAttribute('aria-describedby')).toBe('mailbox-add-encryption-hint');
    });

    it('moves the port from 993 to 143 and back with the choice, as long as the port is the usual one of the other way', async () => {
      await toServerStep();
      expect(port()).toBe('993');

      await choose('starttls');
      expect(port()).toBe('143');
      expect(radio('starttls').checked).toBe(true);
      expect(radio('implicit').checked).toBe(false);

      await choose('implicit');
      expect(port()).toBe('993');
    });

    it('starts on STARTTLS and port 143 when the proposal says so, and moves to 993 with the other choice', async () => {
      await toServerStep(proposalOf({ useSsl: false, port: 143 }));
      expect(radio('starttls').checked).toBe(true);

      await choose('implicit');

      expect(port()).toBe('993');
    });

    it('never changes a port the reader typed himself, also not one of the two usual ports', async () => {
      await toServerStep();
      await type('#mailbox-add-port', '2993');
      await choose('starttls');
      expect(port()).toBe('2993');

      await type('#mailbox-add-port', '993');
      await choose('implicit');
      await choose('starttls');
      expect(port()).toBe('993');
    });

    it('treats the port as not typed again when a new proposal fills the form', async () => {
      await toServerStep();
      await type('#mailbox-add-port', '2993');
      await click('#mailbox-add-back');
      await type('#mailbox-add-address', 'name@hostpoint.ch');
      await click('#mailbox-add-next');
      proposalRequest().flush(proposalOf());
      await settle(fixture);
      expect(port()).toBe('993');

      await choose('starttls');

      expect(port()).toBe('143');
    });

    it('shows on the password step which of the two ways is used, and warns of nothing', async () => {
      await toServerStep();
      await choose('starttls');
      await click('#mailbox-add-server-next');

      expect(textOf(host.querySelector('dt:nth-of-type(3)'))).toBe('Encryption');
      expect(textOf(el('.summary-ssl'))).toBe('Negotiated when connecting (STARTTLS, port 143 is usual)');
      expect(textOf(el('.summary-port'))).toBe('143');
      expect(el('.unencrypted-warning')).toBeNull();
      expect(textOf(host)).not.toMatch(/readable form|unencrypted|without encryption/i);
    });

    it('shows "from the start" on the password step for the usual way', async () => {
      await toPasswordStep();

      expect(textOf(el('.summary-ssl'))).toBe('From the start (port 993 is usual)');
    });

    it('sends useSsl false and port 143 for STARTTLS, and true and 993 for the other way', async () => {
      await toServerStep();
      await choose('starttls');
      await click('#mailbox-add-server-next');
      await typePassword();
      await click('#mailbox-add-save');

      const request = http.expectOne({ method: 'POST', url: CREATE_URL });
      expect(request.request.body).toMatchObject({ useSsl: false, port: 143 });
      request.flush(null, { status: 400, statusText: 'Bad Request' });
    });
  });

  describe('a Microsoft mail server typed by hand', () => {
    const typeMicrosoftHost = async (value: string, proposal: MailboxProposal = proposalOf()): Promise<void> => {
      await toServerStep(proposal);
      await type('#mailbox-add-host', value);
      await click('#mailbox-add-server-next');
    };

    it.each(['outlook.office365.com', 'outlook.office.com', 'imap-mail.outlook.com', 'smtp.office365.com', 'x.outlook.com', 'IMAP.Office365.COM'])(
      'does not offer the password step for %s and says that Microsoft mailboxes do not accept a password here',
      async (value) => {
        await typeMicrosoftHost(value);

        expect(passwordField()).toBeNull();
        expect(host.querySelector('input[type="password"]')).toBeNull();
        expect(el('#mailbox-add-server-form')).not.toBeNull();
        expect(alertText()).toBe(
          'Microsoft mailboxes do not accept a password here. Use the Microsoft sign-in below the fields; Distill never asks for a Microsoft password.',
        );
        http.expectNone(CREATE_URL);
      },
    );

    it('offers the Microsoft sign-in at that place, and it hands the mailbox over to the sign-in by code', async () => {
      await typeMicrosoftHost('outlook.office365.com');
      expect(el<HTMLButtonElement>('#mailbox-add-microsoft-365').disabled).toBe(false);

      await click('#mailbox-add-microsoft-365');

      expect(activeModal.close).toHaveBeenCalledWith({ outcome: 'microsoft', displayName: 'name@hostpoint.ch', mailboxAddress: 'name@hostpoint.ch' });
    });

    it('does not offer the sign-in when it is not set up, and still no password step', async () => {
      await typeMicrosoftHost('outlook.office365.com', proposalOf({ microsoftSignInConfigured: false }));

      expect(textOf(el('.microsoft-note'))).toContain('Settings › Accounts › "Advanced"');
      await click('#mailbox-add-microsoft-365');
      expect(activeModal.close).not.toHaveBeenCalled();
      expect(passwordField()).toBeNull();
    });

    it('goes on to the password step for an ordinary server after the refusal', async () => {
      await typeMicrosoftHost('outlook.office365.com');

      await type('#mailbox-add-host', 'imap.example.org');
      await click('#mailbox-add-server-next');

      expect(passwordField()).not.toBeNull();
      expect(alertText()).toBe('');
    });

    it('refuses a trailing dot as a host name, so it cannot slip past the Microsoft check', async () => {
      await typeMicrosoftHost('outlook.office365.com.');

      expect(alertText()).toContain('Enter only the name of the mail server');
      expect(passwordField()).toBeNull();
    });
  });

  describe('a host typed by hand', () => {
    it.each([
      'imap.example.org#evil',
      'imap.example.org?x=1',
      'imap.example.org%2e',
      '[::1]',
      '[imap.example.org]',
      'imap.exämple.org',
      'gооgle.com',
      'imap。example。org',
      'imap.example.org.',
      'imap..example.org',
      'imap.example.org:993',
      'user@imap.example.org',
      'imap_example.org',
      `${'a'.repeat(64)}.example.org`,
    ])('refuses %s with a plain message and offers no password step', async (value) => {
      await toServerStep();

      await type('#mailbox-add-host', value);
      await click('#mailbox-add-server-next');

      expect(alertText()).toBe(
        'Enter only the name of the mail server, for example imap.example.com: letters a-z, digits, hyphens and dots, without https://, without a port, without spaces. If the name contains accented or other special characters, use the spelling that starts with "xn--" (your provider gives it to you).',
      );
      expect(passwordField()).toBeNull();
      http.expectNone(CREATE_URL);
    });

    it('accepts a name in its xn-- form and an IPv4 address', async () => {
      await toServerStep();

      await type('#mailbox-add-host', 'imap.xn--bcher-kva.example');
      await click('#mailbox-add-server-next');
      expect(passwordField()).not.toBeNull();
      await click('#mailbox-add-back');
      await type('#mailbox-add-host', '192.168.1.5');
      await click('#mailbox-add-server-next');
      expect(passwordField()).not.toBeNull();
    });
  });

  describe('the password step', () => {
    it('shows exactly the server the password goes to, as corrected, and a password field with its own hidden identity and the opt-out attributes', async () => {
      await toServerStep();
      await type('#mailbox-add-host', ' imap.example.org ');
      await type('#mailbox-add-port', '143');
      await click('#mailbox-add-server-next');

      expect(textOf(el('.summary-host'))).toBe('imap.example.org');
      expect(textOf(el('.summary-port'))).toBe('143');
      expect(textOf(el('.summary-user'))).toBe('name@hostpoint.ch');
      const field = passwordField() as HTMLInputElement;
      expect(field.type).toBe('password');
      expect(field.getAttribute('autocomplete')).toBe('new-password');
      expect(field.getAttribute('name')).toBe('mailbox-password');
      expect(field.getAttribute('maxlength')).toBe('800');
      expect(field.getAttribute('aria-describedby')).toContain('mailbox-add-summary');
      expectPasswordManagerOptOut(host, true);
      expectUsernameHint(host, 'name@hostpoint.ch');
    });

    it('carries the user name that will be sent as hidden identity, as corrected on the server step and trimmed', async () => {
      await toServerStep();
      await type('#mailbox-add-user', '  me@example.org ');
      await click('#mailbox-add-server-next');

      expect(textOf(el('.summary-user'))).toBe('me@example.org');
      expectUsernameHint(host, 'me@example.org');
    });

    it('never gives the hidden identity the name of the Distill owner, even for a mailbox user name that is "owner"', async () => {
      await toServerStep();
      await type('#mailbox-add-user', 'owner');
      await click('#mailbox-add-server-next');

      expectUsernameHint(host, 'mailbox:owner');
    });

    it('does not put the hidden identity into the request; only the user name field of the server is sent', async () => {
      await toServerStep();
      await type('#mailbox-add-user', 'me@example.org');
      await click('#mailbox-add-server-next');
      await typePassword();
      await click('#mailbox-add-save');

      const request = http.expectOne({ method: 'POST', url: CREATE_URL });
      expect(Object.keys(request.request.body).sort()).toEqual(['displayName', 'host', 'password', 'port', 'useSsl', 'userName']);
      expect(request.request.body.userName).toBe('me@example.org');
      expect(request.request.body.displayName).toBe('name@hostpoint.ch');
      request.flush(null, { status: 400, statusText: 'Bad Request' });
    });

    it('has no hidden identity on the address step and on the server step', async () => {
      expect(host.querySelector('input[autocomplete="username"]')).toBeNull();
      await toServerStep();
      expect(host.querySelector('input[autocomplete="username"]')).toBeNull();
    });

    it('explains the app password and links the hint to the field for a server without a provider hint', async () => {
      await toPasswordStep(proposalOf({ providerName: 'Kleinfirma', host: 'imap.example.org', appPasswordLikely: true }));

      expect(textOf(el('#mailbox-add-app-password'))).toContain('Kleinfirma usually wants an app password');
      expect(passwordField()?.getAttribute('aria-describedby')).toContain('mailbox-add-app-password');
      expect(el('#mailbox-add-provider-hint')).toBeNull();
    });

    it('shows what the provider of the confirmed server wants instead of the general explanation, with its help pages', async () => {
      await toPasswordStep(proposalOf({ providerName: 'Gmail', host: 'imap.gmail.com', appPasswordLikely: true }));

      expect(textOf(el('#mailbox-add-provider-hint'))).toContain('Google app password');
      expect(el('#mailbox-add-app-password')).toBeNull();
      const links = Array.from(host.querySelectorAll<HTMLAnchorElement>('#mailbox-add-provider-hint a'));
      expect(links.map((link) => link.getAttribute('href'))).toContain('https://myaccount.google.com/apppasswords');
      expect(links.every((link) => link.target === '_blank' && link.rel === 'noopener noreferrer')).toBe(true);
      const describedBy = passwordField()?.getAttribute('aria-describedby') ?? '';
      expect(describedBy).toContain('mailbox-add-provider-hint');
      expect(describedBy).not.toContain('mailbox-add-app-password');
    });

    it('takes the hint from the server as corrected on the server step, not from the proposal', async () => {
      await toServerStep(proposalOf({ providerName: 'GMX', host: 'imap.example.org', appPasswordLikely: true }));
      await type('#mailbox-add-host', 'IMAP.GMX.NET');
      await click('#mailbox-add-server-next');

      expect(textOf(el('#mailbox-add-provider-hint'))).toContain('IMAP');
      expect(el('#mailbox-add-app-password')).toBeNull();
    });

    it('shows neither hint for a server without a provider hint when no app password is likely', async () => {
      await toPasswordStep(proposalOf({ host: 'imap.example.org' }));

      expect(el('#mailbox-add-provider-hint')).toBeNull();
      expect(el('#mailbox-add-app-password')).toBeNull();
    });

    it('sends nothing for an empty or blank password', async () => {
      await toPasswordStep();

      await click('#mailbox-add-save');
      expect(alertText()).toBe('Enter the mailbox password.');
      await typePassword('   ');
      await click('#mailbox-add-save');

      http.expectNone(CREATE_URL);
      expect(alertText()).toBe('Enter the mailbox password.');
      expect(passwordField()?.value).toBe('');
    });

    it('empties the password when going back to the server', async () => {
      await toPasswordStep();
      await typePassword();
      expect(fixture.componentInstance.password()).toBe(SECRET);

      await click('#mailbox-add-back');

      expect(fixture.componentInstance.password()).toBe('');
      expect(passwordField()).toBeNull();
      await click('#mailbox-add-server-next');
      expect(passwordField()?.value).toBe('');
    });

    it('empties the password when the dialog is destroyed', async () => {
      await toPasswordStep();
      await typePassword();

      fixture.destroy();

      expect(fixture.componentInstance.password()).toBe('');
    });

    it('empties the password and closes on cancel without a request', async () => {
      await toPasswordStep();
      await typePassword();

      await click('#mailbox-add-cancel');

      expect(fixture.componentInstance.password()).toBe('');
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      http.expectNone(CREATE_URL);
    });
  });

  describe('saving', () => {
    it('sends the confirmed server and the password, and empties the field before the answer', async () => {
      const request = await createMailbox();

      expect(request.request.body).toEqual({
        displayName: 'name@hostpoint.ch',
        host: 'imap.mail.hostpoint.ch',
        port: 993,
        useSsl: true,
        userName: 'name@hostpoint.ch',
        password: SECRET,
      });
      expect(passwordField()?.value).toBe('');
      expect(fixture.componentInstance.password()).toBe('');
      expect(statusText()).toBe('Saving …');
      expect(fixture.componentInstance.busy()).toBe(true);
      expect(el<HTMLButtonElement>('#mailbox-add-save').disabled).toBe(true);
      request.flush(NEW_ID);
      http.expectOne(TEST_URL).flush({ ok: true, kind: 'Connected', messageCount: 12 });
      answerList();
    });

    it('has emptied the password field already when the request leaves', async () => {
      const request = await createMailbox();

      expect(request.request.body.password).toBe(SECRET);
      expect(passwordWhenCreateLeaves).toBe('');
      request.flush(null, { status: 400, statusText: 'Bad Request' });
    });

    it('sends only one request when save is pressed twice', async () => {
      await toPasswordStep();
      await typePassword();
      await click('#mailbox-add-save');
      await typePassword();
      await click('#mailbox-add-save');

      expect(http.match({ method: 'POST', url: CREATE_URL }).length).toBe(1);
    });

    it('tests the new mailbox at once and shows a working connection in plain words; "Done" hands the id back', async () => {
      const request = await createMailbox();
      request.flush(NEW_ID);
      await settle(fixture);

      expect(statusText()).toBe('Checking … this can take up to 20 seconds.');
      expect(fixture.componentInstance.busy()).toBe(true);
      http.expectOne({ method: 'POST', url: TEST_URL }).flush({ ok: true, kind: 'Connected', messageCount: 12 });
      answerList();
      await settle(fixture);

      expect(textOf(el('.result'))).toBe('Connected. Distill can read the mailbox (12 mails in the inbox).');
      expect(el('.result.result-ok')).not.toBeNull();
      await click('#mailbox-add-done');
      expect(activeModal.close).toHaveBeenCalledWith({ outcome: 'created', accountId: NEW_ID });
      expect(busyWhenLeaving).toBe(false);
      expect(textOf(host)).not.toContain(SECRET);
    });

    it('says the mailbox is kept after a rejected password and offers to change it', async () => {
      const request = await createMailbox();
      request.flush(NEW_ID);
      http.expectOne(TEST_URL).flush({ ok: false, kind: 'AuthenticationFailed', messageCount: null });
      answerList();
      await settle(fixture);

      expect(textOf(el('.result'))).toContain('The mail server rejected the password');
      expect(textOf(host)).toContain('The mailbox is saved.');
      expect(textOf(el('#mailbox-add-result-provider-hint'))).toContain('Hostpoint Control Panel');
      await click('#mailbox-add-change-password');
      expect(activeModal.close).toHaveBeenCalledWith({
        outcome: 'change-password',
        accountId: NEW_ID,
        displayName: 'name@hostpoint.ch',
        userName: 'name@hostpoint.ch',
        host: 'imap.mail.hostpoint.ch',
      });
    });

    it('offers the deliberate release of the new mailbox after the sign-in halt', async () => {
      const request = await createMailbox();
      request.flush(NEW_ID);
      http.expectOne(TEST_URL).flush({ ok: false, kind: 'SignInHalted', messageCount: null });
      answerList();
      await settle(fixture);

      expect(textOf(el('.result'))).toContain('The provider rejected the password three times.');
      await click('[data-testid="sign-in-halt-release"]');
      http.expectOne({ method: 'POST', url: `/api/source-accounts/${NEW_ID}/sign-in-halt/release` }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);

      expect(textOf(host)).toContain('One more try is released.');
      expect(el('[data-testid="sign-in-halt-release"]')).toBeNull();
    });

    it('offers no password change after another failure', async () => {
      const request = await createMailbox();
      request.flush(NEW_ID);
      http.expectOne(TEST_URL).flush({ ok: false, kind: 'ServerUnreachable', messageCount: null });
      answerList();
      await settle(fixture);

      expect(el('#mailbox-add-change-password')).toBeNull();
      expect(el('#mailbox-add-result-provider-hint')).toBeNull();
      expect(textOf(host)).toContain('The mailbox is saved.');
    });

    it('says plainly that the mailbox exists already and offers to go to the list', async () => {
      const request = await createMailbox();
      request.flush(null, { status: 422, statusText: 'Unprocessable Entity' });
      await settle(fixture);

      expect(alertText()).toBe('Distill already has this mailbox (same mail server, same user name). You find it in the list.');
      expect(passwordField()?.value).toBe('');
      http.expectNone(TEST_URL);
      await click('#mailbox-add-to-list');
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    });

    it('names a refused entry (400) and keeps the password empty', async () => {
      const request = await createMailbox();
      request.flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toBe('An entry is invalid or too long. Check the name, mail server and user name.');
      expect(el('#mailbox-add-to-list')).toBeNull();
      expect(textOf(host)).not.toContain(SECRET);
    });
  });

  describe('leaving by itself', () => {
    it('closes when the session ended during the proposal (401), and is not busy then', async () => {
      await type('#mailbox-add-address', 'name@hostpoint.ch');
      await click('#mailbox-add-next');
      proposalRequest().flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
      expect(alertText()).toBe('');
    });

    it('closes when the session ended during the save (401)', async () => {
      const request = await createMailbox();
      request.flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
    });

    it('closes when the session ended during the connection test (401)', async () => {
      const request = await createMailbox();
      request.flush(NEW_ID);
      http.expectOne(TEST_URL).flush(null, { status: 401, statusText: 'Unauthorized' });
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
    });

    it('closes when the page behind it ended during the check of the new mailbox', async () => {
      const request = await createMailbox();
      request.flush(NEW_ID);
      await settle(fixture);
      expect(fixture.componentInstance.flow.step()).toBe('checking');

      page.end();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(busyWhenLeaving).toBe(false);
    });

    it('closes when the page behind it ended during the save, whatever answer comes later', async () => {
      const request = await createMailbox();

      page.end();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      request.flush(NEW_ID);
      await settle(fixture);
      http.expectNone(TEST_URL);
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    });

    it('shows a close button in the check step once the page ended, even if the check never ended, and that button closes', async () => {
      const request = await createMailbox();
      request.flush(NEW_ID);
      await settle(fixture);
      expect(el('#mailbox-add-checking-close')).toBeNull();
      page.end();
      await settle(fixture);
      TestBed.inject(MailboxesPageService).activity.set({ [NEW_ID]: 'testing' });
      await settle(fixture);
      expect(fixture.componentInstance.flow.step()).toBe('checking');
      const dismissals = activeModal.dismiss.mock.calls.length;

      expect(textOf(el('#mailbox-add-checking-close'))).toBe('Close');
      await click('#mailbox-add-checking-close');

      expect(activeModal.dismiss.mock.calls.length).toBe(dismissals + 1);
      expect(fixture.componentInstance.password()).toBe('');
    });

    it('shows no close button in the check step while the page lives, so that the check is not cut off', async () => {
      const request = await createMailbox();
      request.flush(NEW_ID);
      await settle(fixture);

      expect(fixture.componentInstance.flow.step()).toBe('checking');
      expect(el('#mailbox-add-checking-close')).toBeNull();
      expect(host.querySelector('.modal-footer button')).toBeNull();
      http.expectOne(TEST_URL).flush({ ok: true, kind: 'Connected', messageCount: 1 });
      answerList();
    });

    it('closes when the new mailbox is gone during the test (404); the page says so', async () => {
      const request = await createMailbox();
      request.flush(NEW_ID);
      http.expectOne(TEST_URL).flush(null, { status: 404, statusText: 'Not Found' });
      answerList();
      await settle(fixture);

      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
      expect(TestBed.inject(MailboxesPageService).actionErrorKey()).toBe('mailboxes.error.gone');
    });
  });
});
