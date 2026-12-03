// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NEVER } from 'rxjs';
import { REQUEST_TIME_LIMIT } from '../../../../application/polling/request-time-limit.token';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { CLOCK } from '../../../../application/polling/clock.token';
import { WAIT } from '../../../../application/polling/wait.token';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { EndablePage } from '../../../../testing/endable-page.testing';
import { ManualWait } from '../../../../testing/manual-wait.testing';
import { secretPlacesIn, secretPlacesOutsideThePage } from '../../../../testing/secret-leak.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { LinkedDeviceLinkDialogComponent } from './linked-device-link-dialog.component';
import { LinkedDeviceLinkRequest } from './linked-device-link-request.type';

type FlushBody = Parameters<TestRequest['flush']>[0];

const START_URL = '/api/linked-device-links';
const RELINK_URL = '/api/linked-device-links/accounts/acc-9';
const STATUS_URL = '/api/linked-device-links/l-1';
const CANCEL_URL = '/api/linked-device-links/l-1/cancel';
const NOW_MS = Date.parse('2026-12-03T10:00:00Z');
const STARTED = { linkId: 'l-1', expiresUtc: '2026-12-03T10:03:00Z' };
const QR = '2@QrSecretRef0123456789,PublicNoiseKey==,IdentityKey==,AdvSecret==';
const CODE = 'K7QW-M2ZP';
const PHONE = '+41791234567';
const WAITING = { phase: 'Waiting', display: null, data: null, expiresUtc: null, accountId: null, renewed: false, reason: null };
const QR_STEP = { ...WAITING, phase: 'Step', display: 'Qr', data: QR, expiresUtc: '2026-12-03T10:00:20Z' };
const CODE_STEP = { ...WAITING, phase: 'Step', display: 'Code', data: CODE, expiresUtc: '2026-12-03T10:03:00Z' };
const DONE = { ...WAITING, phase: 'Done', accountId: 'acc-1' };
const WHATSAPP: LinkedDeviceLinkRequest = { mode: 'new', network: 'WhatsApp' };
const SIGNAL: LinkedDeviceLinkRequest = { mode: 'new', network: 'Signal' };
const RELINK: LinkedDeviceLinkRequest = { mode: 'relink', network: 'WhatsApp', accountId: 'acc-9', displayName: 'Mein Handy' };

describe('LinkedDeviceLinkDialogComponent', () => {
  let fixture: ComponentFixture<LinkedDeviceLinkDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let wait: ManualWait;
  let page: EndablePage;
  let now: number;
  let activeModal: { close: ReturnType<typeof vi.fn>; dismiss: ReturnType<typeof vi.fn> };
  let consoleSpies: ReturnType<typeof vi.spyOn>[];
  let clipboard: { writeText: ReturnType<typeof vi.fn>; write: ReturnType<typeof vi.fn> };

  const open = async (request: LinkedDeviceLinkRequest = WHATSAPP): Promise<void> => {
    wait = new ManualWait();
    page = new EndablePage();
    now = NOW_MS;
    activeModal = { close: vi.fn(), dismiss: vi.fn() };
    TestBed.configureTestingModule({
      imports: [LinkedDeviceLinkDialogComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        { provide: NgbActiveModal, useValue: activeModal },
        page.provider,
        { provide: WAIT, useValue: wait.wait },
        { provide: REQUEST_TIME_LIMIT, useValue: () => NEVER },
        { provide: CLOCK, useValue: () => now },
        englishTranslation(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(LinkedDeviceLinkDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.componentInstance.configure(request);
    await settle(fixture);
  };

  beforeEach(() => {
    consoleSpies = (['log', 'info', 'warn', 'error', 'debug', 'trace'] as const).map((method) => vi.spyOn(console, method));
    clipboard = { writeText: vi.fn(), write: vi.fn() };
    Object.defineProperty(navigator, 'clipboard', { value: clipboard, configurable: true });
  });

  afterEach(() => {
    http.verify({ ignoreCancelled: true });
    consoleSpies.forEach((spy) => spy.mockRestore());
    Reflect.deleteProperty(navigator, 'clipboard');
  });

  const el = <T extends HTMLElement>(selector: string): T => host.querySelector(selector) as T;
  const click = async (selector: string): Promise<void> => {
    el<HTMLElement>(selector).click();
    await settle(fixture);
  };
  const type = async (selector: string, value: string): Promise<void> => {
    typeInto(el<HTMLInputElement>(selector), value);
    await settle(fixture);
  };
  const statusText = (): string => textOf(el('#linked-device-status'));
  const alertText = (): string => textOf(el('#linked-device-error'));
  const startRequest = (): TestRequest => http.expectOne({ method: 'POST', url: START_URL });
  const status = (): TestRequest => http.expectOne({ method: 'GET', url: STATUS_URL });
  const answer = async (request: TestRequest, body: FlushBody): Promise<void> => {
    request.flush(body);
    await settle(fixture);
  };
  const seconds = async (count: number): Promise<void> => {
    for (let index = 0; index < count; index += 1) {
      now += 1000;
      wait.elapse();
    }
    await settle(fixture);
  };
  const linkSnapshot = (): string => {
    const link = fixture.componentInstance.link;
    return JSON.stringify([
      link.phase(),
      link.step(),
      link.completion(),
      link.messageKey(),
      link.refusalKey(),
      link.failures(),
      link.requestOpen(),
      link.remainingSeconds(),
      link.pending(),
    ]);
  };
  const confirmWhatsApp = async (): Promise<void> => {
    await click('#linked-device-understood');
    await click('#linked-device-not-business');
  };
  const reachQr = async (): Promise<void> => {
    await confirmWhatsApp();
    await click('#linked-device-submit');
    await answer(startRequest(), STARTED);
    await answer(status(), QR_STEP);
  };
  const expectNoSecretOutsideThePage = (secret: string): void => {
    expect(secretPlacesOutsideThePage(secret)).toEqual([]);
    expect(clipboard.writeText).not.toHaveBeenCalled();
    expect(clipboard.write).not.toHaveBeenCalled();
    consoleSpies.forEach((spy) => expect(spy).not.toHaveBeenCalled());
  };

  describe('the form', () => {
    it('explains WhatsApp honestly, with both confirmations, the second number and the way to link', async () => {
      await open();

      expect(textOf(el('#linked-device-title'))).toBe('Connect WhatsApp');
      expect(textOf(host)).toContain('None of it goes to an AI');
      expect(textOf(host)).toContain('WhatsApp forbids such programs and may restrict or ban your account');
      expect(textOf(host)).toContain('Try it with a second number first.');
      expect(textOf(el('label[for="linked-device-understood"]'))).toBe('I have understood this.');
      expect(textOf(el('label[for="linked-device-not-business"]'))).toBe('This is a normal WhatsApp account, not a WhatsApp Business account.');
      expect(el<HTMLInputElement>('#linked-device-method-qr').checked).toBe(true);
      expect(textOf(el('#linked-device-method-code-hint'))).toContain('"Chrome (Windows)"');
      expect(el('#linked-device-phone')).toBeNull();
      expect(host.querySelector('app-qr-code')).toBeNull();
      expect(textOf(host)).not.toContain('with AI');
    });

    it('explains Signal without the Business question and the code, but with the second screen', async () => {
      await open(SIGNAL);

      expect(textOf(el('#linked-device-title'))).toBe('Connect Signal');
      expect(textOf(host)).toContain('sees "Delivered" as soon as Distill received the message');
      expect(el('#linked-device-not-business')).toBeNull();
      expect(el('#linked-device-method-code')).toBeNull();
      expect(textOf(host)).toContain('You need a second screen for this');
    });

    it('sends nothing until it was understood and, for WhatsApp, confirmed that it is no Business account', async () => {
      await open();

      await click('#linked-device-submit');
      expect(alertText()).toBe('First confirm that you read the explanation.');

      await click('#linked-device-understood');
      await click('#linked-device-submit');
      expect(alertText()).toContain('Confirm that it is not a WhatsApp Business account.');
      http.expectNone(START_URL);
    });

    it('asks for a valid phone number for the code and sends nothing with a wrong one', async () => {
      await open();
      await confirmWhatsApp();
      await click('#linked-device-method-code');

      await click('#linked-device-submit');
      expect(alertText()).toBe('Enter the phone number.');
      expect(document.activeElement).toBe(el('#linked-device-phone'));

      await type('#linked-device-phone', '0791234567');
      await click('#linked-device-submit');
      expect(alertText()).toContain('must start with + and the country code');
      http.expectNone(START_URL);
    });

    it('sends the QR way with the confirmation and the name', async () => {
      await open();
      await confirmWhatsApp();
      await type('#linked-device-name', '  Privat  ');
      await click('#linked-device-submit');

      expect(startRequest().request.body).toEqual({ network: 'WhatsApp', method: 'Qr', displayName: 'Privat', notBusinessConfirmed: true });
    });

    it('sends the code way with the phone number without spaces, and keeps the number nowhere else', async () => {
      await open();
      await confirmWhatsApp();
      await click('#linked-device-method-code');
      await type('#linked-device-phone', '+41 79 123 45 67');
      expect(secretPlacesIn(host, '+41 79 123 45 67')).toEqual(['input.value']);
      await click('#linked-device-submit');

      expect(startRequest().request.body).toEqual({ network: 'WhatsApp', method: 'Code', phone: PHONE, notBusinessConfirmed: true });
      expectNoSecretOutsideThePage(PHONE);
    });

    it('sends Signal without the Business confirmation and the QR way', async () => {
      await open(SIGNAL);
      await click('#linked-device-understood');
      await click('#linked-device-submit');

      expect(startRequest().request.body).toEqual({ network: 'Signal', method: 'Qr', notBusinessConfirmed: false });
    });

    it.each([
      [429, { kind: 'LinkPending' }, 'A link is already running.'],
      [409, { kind: 'HelperMissing', reason: 'FileMissing' }, 'is not installed or cannot be found'],
    ])('stays on the form and says why a start was refused (%s)', async (code, body, text) => {
      await open();
      await confirmWhatsApp();
      await click('#linked-device-submit');
      startRequest().flush(body, { status: code, statusText: 'refused' });
      await settle(fixture);

      expect(alertText()).toContain(text);
      expect(el('#linked-device-form')).not.toBeNull();
    });
  });

  describe('the QR step', () => {
    it('draws the QR code only in the step, with the countdown and the state', async () => {
      await open();
      await confirmWhatsApp();
      await click('#linked-device-submit');
      expect(statusText()).toBe('Distill is starting the link …');
      await answer(startRequest(), STARTED);

      expect(host.querySelector('app-qr-code')).toBeNull();
      expect(textOf(el('#linked-device-valid-for'))).toBe('Still valid: 3:00');
      await answer(status(), QR_STEP);

      expect(host.querySelectorAll('app-qr-code svg rect.qr-dark').length).toBeGreaterThan(0);
      expect(statusText()).toBe('Waiting for your phone …');
      expect(textOf(host)).toContain('Settings › Linked devices › Link a device');
      await seconds(2);
      expect(textOf(el('#linked-device-valid-for'))).toBe('Still valid: 2:58');
      status().flush(QR_STEP);
    });

    it('puts the QR string into no attribute and no text of the dialog, nor the title, the address, the clipboard or the console', async () => {
      await open();
      await reachQr();

      expect(secretPlacesIn(host, QR)).toEqual([]);
      expect(secretPlacesIn(document.documentElement, QR)).toEqual([]);
      for (const part of QR.split(',')) expect(secretPlacesIn(document.documentElement, part)).toEqual([]);
      expect(encodeURIComponent(document.documentElement.outerHTML)).not.toContain(encodeURIComponent(QR));
      expect(el('svg.qr-code').getAttribute('aria-label')).toBe('QR code for pairing');
      expectNoSecretOutsideThePage(QR);
    });

    it.each([
      ['Waiting', WAITING, false],
      ['Done', DONE, true],
      ['Failed', { ...WAITING, phase: 'Failed', reason: 'Expired' }, true],
    ])('keeps the QR string nowhere once the phase is %s', async (_phase, body, ended) => {
      await open();
      await reachQr();
      expect(linkSnapshot()).toContain(QR);
      await seconds(2);
      await answer(status(), body);

      expect(host.querySelector('app-qr-code')).toBeNull();
      expect(fixture.componentInstance.link.step()).toBeNull();
      expect(linkSnapshot()).not.toContain(QR);
      expect(host.innerHTML).not.toContain(QR);
      expectNoSecretOutsideThePage(QR);
      if (ended) {
        expect(wait.pendingCount).toBe(0);
        await seconds(0);
        http.expectNone(STATUS_URL);
      }
    });

    it('keeps the QR string nowhere once the link was cancelled', async () => {
      await open();
      await reachQr();
      await click('#linked-device-close');

      expect(fixture.componentInstance.link.step()).toBeNull();
      expect(linkSnapshot()).not.toContain(QR);
      expect(host.querySelector('app-qr-code')).toBeNull();
      expectNoSecretOutsideThePage(QR);
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      expect(wait.pendingCount).toBe(0);
      http.expectNone(STATUS_URL);
    });
  });

  describe('the code step', () => {
    it('shows the pairing code in large letters only in its own element, with the "Chrome (Windows)" hint', async () => {
      await open();
      await confirmWhatsApp();
      await click('#linked-device-method-code');
      await type('#linked-device-phone', PHONE);
      await click('#linked-device-submit');
      await answer(startRequest(), STARTED);
      await answer(status(), CODE_STEP);

      expect(textOf(el('#linked-device-code'))).toBe(CODE);
      expect(secretPlacesIn(host, CODE)).toEqual(['code#text']);
      expect(secretPlacesIn(document.documentElement, CODE.replace('-', ''))).toEqual([]);
      expect(textOf(host)).toContain('Link with phone number instead');
      expect(textOf(host)).toContain('"Chrome (Windows)". That is Distill.');
      expectNoSecretOutsideThePage(CODE);

      await seconds(2);
      await answer(status(), WAITING);
      expect(host.innerHTML).not.toContain(CODE);
    });
  });

  describe('the end', () => {
    it('says it is done and closes with the account and the typed name', async () => {
      await open();
      await confirmWhatsApp();
      await type('#linked-device-name', 'Privat');
      await click('#linked-device-submit');
      await answer(startRequest(), STARTED);
      await answer(status(), QR_STEP);
      await seconds(2);
      await answer(status(), DONE);

      expect(textOf(host)).toContain('Connected. Distill stored the account.');
      expect(textOf(host)).toContain('"Klacks Distill (read-only)"');
      expect(document.activeElement).toBe(el('#linked-device-finish'));
      await click('#linked-device-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-1', displayName: 'Privat', renewed: false });
    });

    it('names the network when no name was typed', async () => {
      await open(SIGNAL);
      await click('#linked-device-understood');
      await click('#linked-device-submit');
      await answer(startRequest(), STARTED);
      await answer(status(), DONE);
      await click('#linked-device-finish');

      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-1', displayName: 'Signal', renewed: false });
    });

    it('says why the link failed and starts it again with the same form', async () => {
      await open();
      await confirmWhatsApp();
      await click('#linked-device-submit');
      await answer(startRequest(), STARTED);
      await answer(status(), { ...WAITING, phase: 'Failed', reason: 'NetworkRefused' });

      expect(statusText()).toContain('If you only just removed the device, wait a few hours.');
      expect(el('#linked-device-restart').getAttribute('aria-label') ?? textOf(el('#linked-device-restart'))).toContain('Start the link again');
      await click('#linked-device-restart');

      expect(startRequest().request.body).toEqual({ network: 'WhatsApp', method: 'Qr', notBusinessConfirmed: true });
      expect(el('#linked-device-form')).toBeNull();
    });

    it('offers no restart for a Business account', async () => {
      await open();
      await confirmWhatsApp();
      await click('#linked-device-submit');
      await answer(startRequest(), STARTED);
      await answer(status(), { ...WAITING, phase: 'Failed', reason: 'BusinessAccount' });

      expect(statusText()).toContain('This is a WhatsApp Business account.');
      expect(el('#linked-device-restart')).toBeNull();
    });

    it('offers to ask again after three failed questions', async () => {
      await open();
      await confirmWhatsApp();
      await click('#linked-device-submit');
      await answer(startRequest(), STARTED);
      status().error(new ProgressEvent('error'));
      await seconds(2);
      status().error(new ProgressEvent('error'));
      await seconds(2);
      status().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(statusText()).toContain('Distill cannot be reached right now');
      await click('#linked-device-retry');
      await seconds(1);
      await answer(status(), WAITING);
      expect(statusText()).toBe('Waiting for the code of the helper program …');
    });
  });

  describe('closing', () => {
    it('cancels a running link, says it can take up to 10 seconds and closes when the API answered', async () => {
      await open();
      await reachQr();
      await click('#linked-device-close');

      expect(statusText()).toBe('Cancelling the link … this can take up to 10 seconds.');
      expect(el<HTMLButtonElement>('#linked-device-close').disabled).toBe(true);
      expect(activeModal.dismiss).not.toHaveBeenCalled();

      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    });

    it('waits for an open start before it cancels and closes', async () => {
      await open();
      await confirmWhatsApp();
      await click('#linked-device-submit');

      expect(fixture.componentInstance.allowDismiss()).toBe(false);
      await settle(fixture);
      expect(statusText()).toBe('Ending the link …');

      await answer(startRequest(), STARTED);
      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    });

    it('lets the form be closed at once', async () => {
      await open();

      expect(fixture.componentInstance.allowDismiss()).toBe(true);
    });

    it('closes by itself when the page behind it ends, giving the link back', async () => {
      await open();
      await reachQr();

      page.end();
      await settle(fixture);

      http.expectOne({ method: 'POST', url: CANCEL_URL }).flush(null, { status: 204, statusText: 'No Content' });
      await settle(fixture);
      expect(activeModal.dismiss).toHaveBeenCalledTimes(1);
    });
  });

  describe('a re-link', () => {
    it('asks only for the way and closes as renewed with the stored name', async () => {
      await open(RELINK);

      expect(textOf(el('#linked-device-title'))).toBe('Link "Mein Handy" again');
      expect(el('#linked-device-understood')).toBeNull();
      expect(el('#linked-device-name')).toBeNull();
      await click('#linked-device-submit');
      const sent = http.expectOne({ method: 'POST', url: RELINK_URL });
      expect(sent.request.body).toEqual({ method: 'Qr' });
      await answer(sent, STARTED);
      await answer(status(), { ...DONE, accountId: 'acc-9', renewed: true });

      expect(textOf(host)).toContain('Linked again.');
      await click('#linked-device-finish');
      expect(activeModal.close).toHaveBeenCalledWith({ accountId: 'acc-9', displayName: 'Mein Handy', renewed: true });
    });
  });
});
