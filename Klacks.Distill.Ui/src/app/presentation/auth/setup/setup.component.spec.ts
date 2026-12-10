// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { PlatformLocation } from '@angular/common';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { MockPlatformLocation } from '@angular/common/testing';
import { ApplicationRef, importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router, Routes } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { SessionService } from '../../../application/session/session.service';
import { SetupLinkCodeService } from '../../../application/session/setup-link-code.service';
import { BrowserPasskeyService } from '../../../infrastructure/webauthn/browser-passkey.service';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../testing/username-hint.testing';
import { SetupComponent } from './setup.component';

describe('SetupComponent', () => {
  let fixture: ComponentFixture<SetupComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let navigateByUrl: ReturnType<typeof vi.spyOn>;
  let translate: TranslateService;

  let passkeyCreate: ReturnType<typeof vi.fn>;
  let passkeySupported = true;
  let platform: MockPlatformLocation;

  const configure = (codeRequired: boolean, passkeysEnabled: boolean, hash: string, routes: Routes): void => {
    platform = new MockPlatformLocation({ startUrl: `http://distill.test/setup${hash}` });
    passkeyCreate = vi.fn();
    TestBed.configureTestingModule({
      imports: [SetupComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter(routes),
        { provide: PlatformLocation, useValue: platform },
        { provide: BrowserPasskeyService, useValue: { supported: () => passkeySupported, create: passkeyCreate, get: vi.fn() } },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(SetupLinkCodeService).capture();
    translate = TestBed.inject(TranslateService);
    translate.use('en');
    const session = TestBed.inject(SessionService);
    session.passwordMinLength.set(14);
    session.passwordMaxLength.set(100);
    session.setupCodeRequired.set(codeRequired);
    session.passkeysEnabled.set(passkeysEnabled);
    http = TestBed.inject(HttpTestingController);
  };

  const create = async (codeRequired = false, passkeysEnabled = false, hash = ''): Promise<void> => {
    configure(codeRequired, passkeysEnabled, hash, []);
    navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    fixture = TestBed.createComponent(SetupComponent);
    fixture.detectChanges();
    await fixture.whenStable();
    host = fixture.nativeElement as HTMLElement;
  };

  afterEach(() => {
    passkeySupported = true;
    http.verify();
    vi.restoreAllMocks();
  });

  const input = (id: string): HTMLInputElement => host.querySelector(`#${id}`) as HTMLInputElement;
  const alertText = (): string => (host.querySelector('#setup-error')?.textContent ?? '').trim();

  const type = async (id: string, value: string): Promise<void> => {
    input(id).value = value;
    input(id).dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const fill = async (password: string, repeat = password): Promise<void> => {
    await type('setup-password', password);
    await type('setup-repeat', repeat);
  };

  const submit = async (): Promise<void> => {
    (host.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit', { cancelable: true }));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const chooseApp = async (): Promise<void> => {
    (host.querySelector('#setup-choose-app') as HTMLButtonElement).click();
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const answer = async (status: number): Promise<void> => {
    http.expectOne({ method: 'POST', url: '/api/session/setup' }).flush(null, { status, statusText: 'x' });
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const CODE_CHECK = { method: 'POST', url: '/api/session/setup/code' };
  const codeAnswer = async (status: number, headers?: Record<string, string>): Promise<void> => {
    http.expectOne(CODE_CHECK).flush(null, { status, statusText: 'x', headers });
    fixture.detectChanges();
    await fixture.whenStable();
  };

  it('refuses a password of only spaces with its own plain message and sends nothing', async () => {
    await create();
    await fill(' '.repeat(20));

    await submit();

    expect(alertText()).toBe('A password of only spaces does not work. Choose one with letters, digits or signs.');
    http.expectNone('/api/session/setup');
  });

  it('shows the length rule of the API and asks the browser for a new password in both fields', async () => {
    await create();

    expect(host.querySelector('.intro')?.textContent).toContain('at least 14 characters');
    expect(host.querySelector('.rules')?.textContent).toContain('14 to 100 characters');
    for (const id of ['setup-password', 'setup-repeat']) {
      expect(input(id).getAttribute('autocomplete')).toBe('new-password');
      expect(input(id).getAttribute('maxlength')).toBe('100');
      expect(input(id).getAttribute('aria-describedby')).toBe('setup-rules setup-error');
      expect(host.querySelector(`label[for="${id}"]`)).not.toBeNull();
    }
    expect(document.activeElement === input('setup-password') || input('setup-password').hasAttribute('ngbautofocus')).toBe(true);
    expect(host.querySelector('#setup-error')?.getAttribute('role')).toBe('alert');
  });

  it('offers password managers a hidden, read-only user name field and keeps the request body unchanged', async () => {
    await create();
    expectUsernameHint(host);
    expectPasswordManagerOptOut(host, false);
    await fill('a long enough password');

    await submit();

    expect(http.expectOne({ method: 'POST', url: '/api/session/setup' }).request.body).toEqual({ password: 'a long enough password' });
  });

  it('refuses a too short password and two different entries without sending', async () => {
    await create();

    await fill('too short');
    await submit();
    expect(alertText()).toBe('The password must be 14 to 100 characters long.');

    await fill('a long enough password', 'a long enough passw0rd');
    await submit();
    expect(alertText()).toBe('The two entries differ.');

    http.expectNone('/api/session/setup');
  });

  it('sends the password once, empties both fields before the answer and opens the dashboard on 204', async () => {
    await create();
    await fill('a long enough password');

    await submit();

    const request = http.expectOne({ method: 'POST', url: '/api/session/setup' });
    expect(request.request.body).toEqual({ password: 'a long enough password' });
    expect(fixture.componentInstance.password()).toBe('');
    expect(fixture.componentInstance.repeat()).toBe('');
    expect(input('setup-password').value).toBe('');
    expect(input('setup-repeat').value).toBe('');
    expect((host.querySelector('#setup-submit') as HTMLButtonElement).disabled).toBe(true);
    request.flush(null, { status: 204, statusText: 'No Content' });
    await fixture.whenStable();

    expect(navigateByUrl).toHaveBeenCalledWith('/dashboard');
  });

  it('explains on 409 that Distill is set up already and offers the sign-in instead of the submit', async () => {
    await create();
    await fill('a long enough password');
    await submit();

    await answer(409);

    expect(alertText()).toBe('Distill is already set up. Sign in with your password.');
    expect(host.querySelector('#setup-submit')).toBeNull();
    (host.querySelector('#setup-to-login') as HTMLButtonElement).click();
    expect(navigateByUrl).toHaveBeenCalledWith('/login');
  });

  it.each([
    [400, 'The password must be 14 to 100 characters long.'],
    [0, 'errors.unreachable'],
    [413, 'errors.generic'],
    [500, 'errors.generic'],
  ])('maps status %i to its text and stays usable', async (status, expected) => {
    await create();
    await fill('a long enough password');
    await submit();

    await answer(status);

    const text = expected.includes(' ') ? expected : translate.instant(expected);
    expect(alertText()).toBe(text);
    expect((host.querySelector('#setup-submit') as HTMLButtonElement).disabled).toBe(false);
    expect(navigateByUrl).not.toHaveBeenCalled();
  });

  it('sends no second request while the first one runs', async () => {
    await create();
    await fill('a long enough password');
    await submit();
    await fill('a long enough password');

    await submit();

    const requests = http.match('/api/session/setup');
    expect(requests.length).toBe(1);
    requests[0].flush(null, { status: 204, statusText: 'No Content' });
  });

  it('shows no setup code field in the local mode', async () => {
    await create();

    expect(host.querySelector('#setup-code')).toBeNull();
  });

  it('asks first to confirm the server with the setup code in the internet mode without a link and sends nothing without it', async () => {
    await create(true);

    expect(host.querySelector('#setup-server-intro')?.textContent?.trim()).toBe(
      'To set up Distill you need the code from the setup link. That makes sure this server belongs to you.',
    );
    expect(host.querySelector('#setup-code-hint')?.textContent).not.toContain('sudo');
    expect(host.querySelector('#setup-admin-hint')?.textContent).toContain('For administrators: sudo distill-setup-link');
    expect(host.querySelector('#setup-code-hint')?.textContent).not.toContain('log');
    expect(host.querySelector('#setup-password')).toBeNull();
    expect(host.querySelector('#setup-code-from-link')).toBeNull();

    await submit();

    expect(alertText()).toBe('Open the setup link from the installation again, or type the code from it.');
    expect(host.querySelector('#setup-password')).toBeNull();
    http.expectNone('/api/session/setup/authenticator');
    http.expectNone('/api/session/setup/code');
  });

  it('checks a typed code with the API before it goes on to the password', async () => {
    await create(true);
    await type('setup-code', 'abcd-efgh-jkmn-pqrs');

    await submit();
    expect(http.expectOne(CODE_CHECK).request.body).toEqual({ setupCode: 'abcd-efgh-jkmn-pqrs' });
    expect(host.querySelector('#setup-password')).toBeNull();
    await submit();
    http.expectNone('/api/session/setup/code');
  });

  it('goes on to the password after the server step once the API accepted the code', async () => {
    await create(true);
    await type('setup-code', 'abcd-efgh-jkmn-pqrs');
    await submit();

    await codeAnswer(204);

    expect(host.querySelector('#setup-code')).toBeNull();
    expect(host.querySelector('#setup-password')).not.toBeNull();
    expect(host.querySelector('#setup-code-from-link')).toBeNull();
    http.expectNone('/api/session/setup/authenticator');
  });

  it('checks the code from the setup link silently, removes it from the address at once and never shows the code window', async () => {
    await create(true, false, '#code=ABCD-EFGH-JKMN-PQRS');

    expect(platform.url).toBe('/setup');
    expect(host.querySelector('#setup-code')).toBeNull();
    expect(host.querySelector('#setup-server-intro')).toBeNull();
    expect(host.querySelector('#setup-submit')).toBeNull();
    expect(host.querySelector('#setup-checking-link')?.textContent).toContain('Distill is checking the setup link');
    const check = http.expectOne(CODE_CHECK);
    expect(check.request.body).toEqual({ setupCode: 'ABCD-EFGH-JKMN-PQRS' });
    check.flush(null, { status: 204, statusText: 'x' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(host.querySelector('#setup-code')).toBeNull();
    expect(host.querySelector('#setup-code-from-link')?.textContent).toContain('Setup code taken from the link');
    await fill('a long enough password');

    await submit();
    await chooseApp();

    const start = http.expectOne({ method: 'POST', url: '/api/session/setup/authenticator' });
    expect(start.request.body).toEqual({ setupCode: 'ABCD-EFGH-JKMN-PQRS' });
    start.flush(ENROLMENT);
  });

  it('ignores a malformed code in the link, still removes it from the address and asks for the code', async () => {
    await create(true, false, '#code=<b>x</b>');

    expect(platform.url).toBe('/setup');
    expect(input('setup-code').value).toBe('');
    expect(host.querySelector('#setup-code-from-link')).toBeNull();
  });

  it('shows the code window with an empty field and the plain hint when the silent check refuses the code from the link (403)', async () => {
    await create(true, false, '#code=ABCD-EFGH-JKMN-PQRS');

    await codeAnswer(403);

    expect(alertText()).toBe('This setup code does not fit. Open the current setup link from the installation; after a reset an older link no longer works.');
    expect(input('setup-code').value).toBe('');
    expect(host.querySelector('#setup-admin-hint')?.textContent).toContain('sudo distill-setup-link');
    expect(host.querySelector('#setup-code-from-link')).toBeNull();
    expect(host.querySelector('#setup-password')).toBeNull();
  });

  it('shows the wait when the silent check of the link code is blocked (429)', async () => {
    await create(true, false, '#code=ABCD-EFGH-JKMN-PQRS');

    await codeAnswer(429, { 'Retry-After': '900' });

    expect(alertText()).toBe('Too many wrong codes. The setup is blocked for 15 min; try again afterwards.');
    expect(input('setup-code').value).toBe('ABCD-EFGH-JKMN-PQRS');
  });

  it('offers the sign-in without a code field when the silent check finds an owner (404)', async () => {
    await create(true, false, '#code=ABCD-EFGH-JKMN-PQRS');

    await codeAnswer(404);

    expect(alertText()).toBe('Distill is already set up. Sign in with your password.');
    expect(host.querySelector('#setup-to-login')).not.toBeNull();
    expect(host.querySelector('#setup-code')).toBeNull();
    expect(host.querySelector('#setup-server-intro')).toBeNull();
  });

  it('keeps the link code in the window after a failure that is not about the code, so "Next" tries again', async () => {
    await create(true, false, '#code=ABCD-EFGH-JKMN-PQRS');

    await codeAnswer(500);

    expect(input('setup-code').value).toBe('ABCD-EFGH-JKMN-PQRS');
    await submit();
    await codeAnswer(204);
    expect(host.querySelector('#setup-password')).not.toBeNull();
  });

  it('does not claim the link when the owner typed another code after a failed check', async () => {
    await create(true, false, '#code=ABCD-EFGH-JKMN-PQRS');
    await codeAnswer(500);
    await type('setup-code', 'abcd-efgh-jkmn-pqrt');

    await submit();
    await codeAnswer(204);

    expect(host.querySelector('#setup-password')).not.toBeNull();
    expect(host.querySelector('#setup-code-from-link')).toBeNull();
  });

  it('empties the link code when the code is refused later at the authenticator (403)', async () => {
    await create(true, false, '#code=ABCD-EFGH-JKMN-PQRS');
    await codeAnswer(204);
    await fill('a long enough password');
    await submit();
    await chooseApp();

    await authenticatorAnswer(403);

    expect(alertText()).toBe('This setup code does not fit. Open the current setup link from the installation; after a reset an older link no longer works.');
    expect(input('setup-code').value).toBe('');
    expect(host.querySelector('#setup-code-from-link')).toBeNull();
    expect(host.querySelector('#setup-password')).toBeNull();
  });

  it('ignores a code of the wrong length in the link and asks for the code', async () => {
    await create(true, false, '#code=ABCD-EFGH');

    expect(input('setup-code').value).toBe('');
    expect(host.querySelector('#setup-code-from-link')).toBeNull();
  });

  it('gives the code from the link to the page once only', async () => {
    await create(true, false, '#code=ABCD-EFGH-JKMN-PQRS');
    await codeAnswer(204);

    expect(TestBed.inject(SetupLinkCodeService).take()).toBeNull();
  });

  it.each([
    ['a cancelled navigation', '/blocked'],
    ['a failed navigation', '/nowhere'],
  ])('never brings the code back into the address after %s', async (_, target) => {
    configure(true, false, '#code=ABCD-EFGH-JKMN-PQRS', [
      { path: 'setup', component: SetupComponent },
      { path: 'blocked', canActivate: [() => false], children: [] },
    ]);
    const router = TestBed.inject(Router);
    router.initialNavigation();
    await TestBed.inject(ApplicationRef).whenStable();
    expect(platform.url).toBe('/setup');

    await router.navigateByUrl(target).catch(() => false);
    await TestBed.inject(ApplicationRef).whenStable();

    expect(platform.url).toBe('/setup');
    expect(router.url).toBe('/setup');
    platform.back();
    expect(platform.url).not.toContain('code');
    http.match(CODE_CHECK).forEach((request) => request.flush(null, { status: 204, statusText: 'x' }));
    http.verify();
    http = TestBed.inject(HttpTestingController);
  });

  it('ignores a link in the local mode', async () => {
    await create(false, false, '#code=ABCD-EFGH-JKMN-PQRS');

    expect(platform.url).toBe('/setup');
    expect(host.querySelector('#setup-code')).toBeNull();
    expect(host.querySelector('#setup-code-from-link')).toBeNull();
    expect(host.querySelector('#setup-password')).not.toBeNull();
  });

  const ENROLMENT = { secret: 'GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ', otpAuthUri: 'otpauth://totp/Distill:owner?secret=GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ&issuer=Distill', expiresUtc: '2026-12-05T08:10:00Z', enrolmentId: 'a1b2' };
  const CODES = ['ABCDE-FGH23', 'JKMNP-QRS45'];
  const authenticatorAnswer = async (status: number, body: object | null = null, headers?: Record<string, string>): Promise<void> => {
    http.expectOne({ method: 'POST', url: '/api/session/setup/authenticator' }).flush(body, { status, statusText: 'x', headers });
    fixture.detectChanges();
    await fixture.whenStable();
  };
  const confirmServer = async (): Promise<void> => {
    await type('setup-code', 'abcd-efgh-jkmn-pqrs');
    await submit();
    await codeAnswer(204);
  };
  const toAuthenticator = async (passkeysEnabled = false): Promise<void> => {
    await create(true, passkeysEnabled);
    await confirmServer();
    await fill('a long enough password');
    await submit();
    await chooseApp();
    const start = http.expectOne({ method: 'POST', url: '/api/session/setup/authenticator' });
    expect(start.request.body).toEqual({ setupCode: 'abcd-efgh-jkmn-pqrs' });
    start.flush(ENROLMENT);
    fixture.detectChanges();
    await fixture.whenStable();
  };

  it('starts the authenticator with the setup code in the internet mode and shows the QR code and the key in groups', async () => {
    await toAuthenticator();

    http.expectNone('/api/session/setup');
    expect(host.querySelector('#setup-qr svg')?.getAttribute('aria-label')).toBe('QR code for the authenticator app');
    expect(host.querySelector('#setup-manual-key')?.textContent?.trim()).toBe('GEZD GNBV GY3T QOJQ GEZD GNBV GY3T QOJQ');
    expect(host.querySelector('#setup-password')).toBeNull();
    expect(input('setup-totp-code').getAttribute('inputmode')).toBe('numeric');
  });

  it('sets up with password, setup code, enrolment and app code, then shows the codes once and opens the dashboard after the confirmation', async () => {
    await toAuthenticator();
    await type('setup-totp-code', '123 456');

    await submit();

    const request = http.expectOne({ method: 'POST', url: '/api/session/setup' });
    expect(request.request.body).toEqual({
      password: 'a long enough password',
      setupCode: 'abcd-efgh-jkmn-pqrs',
      enrolmentId: 'a1b2',
      totpCode: '123 456',
    });
    request.flush({ recoveryCodes: CODES });
    fixture.detectChanges();
    await fixture.whenStable();
    expect(Array.from(host.querySelectorAll('#recovery-codes-list li')).map((item) => item.textContent?.trim())).toEqual(CODES);
    expect(navigateByUrl).not.toHaveBeenCalled();
    const finish = host.querySelector('#setup-finish') as HTMLButtonElement;
    expect(finish.disabled).toBe(true);

    input('recovery-codes-saved').click();
    fixture.detectChanges();
    await fixture.whenStable();
    finish.click();
    expect(navigateByUrl).toHaveBeenCalledWith('/dashboard');
  });

  const toChoice = async (passkeysEnabled = true): Promise<void> => {
    await create(true, passkeysEnabled);
    await confirmServer();
    await fill('a long enough password');
    await submit();
  };

  const toPasskeyStep = async (): Promise<void> => {
    await toChoice();
    (host.querySelector('#setup-choose-passkey') as HTMLButtonElement).click();
    fixture.detectChanges();
    await fixture.whenStable();
  };

  it('asks after the password for the second way in, recommends the passkey and sends nothing yet', async () => {
    await toChoice();

    expect(host.querySelector('#setup-choice-intro')?.textContent).toContain('My profile');
    expect(host.querySelector('#setup-choose-passkey')?.textContent).toContain('Passkey (recommended)');
    expect(host.querySelector('#setup-choose-app')).not.toBeNull();
    expect(host.querySelector('#setup-no-passkey')).toBeNull();
    expect(host.querySelector('#setup-password')).toBeNull();
    http.expectNone('/api/session/setup/authenticator');
    http.expectNone('/api/session/setup/passkey/options');
  });

  it('offers only the app, with the reason, when the browser cannot do passkeys', async () => {
    passkeySupported = false;
    await toChoice();

    expect(host.querySelector('#setup-choose-passkey')).toBeNull();
    expect(host.querySelector('#setup-no-passkey')?.textContent).toContain('cannot set up passkeys');
    await chooseApp();
    http.expectOne({ method: 'POST', url: '/api/session/setup/authenticator' }).flush(ENROLMENT);
  });

  it('explains the passkey in plain words and sets up with password, setup code, name and the browser answer', async () => {
    await toPasskeyStep();
    expect(host.querySelector('#setup-passkey-intro')?.textContent).toContain('fingerprint, face or device PIN');
    expect(host.querySelector('#setup-passkey-intro')?.textContent).toContain('QR code');
    expect(host.querySelector('#setup-passkey-intro')?.textContent).toContain('never leave the device');
    const credential = { id: 'AQ', rawId: 'AQ', type: 'public-key', response: {}, clientExtensionResults: {} };
    passkeyCreate.mockResolvedValue(credential);
    await type('setup-passkey-label', 'Laptop');

    await submit();
    const options = http.expectOne({ method: 'POST', url: '/api/session/setup/passkey/options' });
    expect(options.request.body).toEqual({ setupCode: 'abcd-efgh-jkmn-pqrs' });
    options.flush({ challenge: 'AQID' });
    await fixture.whenStable();
    const setup = http.expectOne({ method: 'POST', url: '/api/session/setup' });
    expect(setup.request.body.password).toBe('a long enough password');
    expect(setup.request.body.setupCode).toBe('abcd-efgh-jkmn-pqrs');
    expect(setup.request.body.passkeyLabel).toBe('Laptop');
    expect(setup.request.body.passkeyCredential.id).toBe('AQ');
    expect(setup.request.body.enrolmentId).toBeUndefined();
    setup.flush({ recoveryCodes: CODES });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(Array.from(host.querySelectorAll('#recovery-codes-list li')).map((item) => item.textContent?.trim())).toEqual(CODES);
    input('recovery-codes-saved').click();
    fixture.detectChanges();
    await fixture.whenStable();
    (host.querySelector('#setup-finish') as HTMLButtonElement).click();
    expect(navigateByUrl).toHaveBeenCalledWith('/dashboard');
  });

  it('stays on the passkey step with a retry text when the ceremony expired, and can go back to the choice', async () => {
    await toPasskeyStep();
    passkeyCreate.mockResolvedValue({ id: 'AQ', rawId: 'AQ', type: 'public-key', response: {}, clientExtensionResults: {} });
    await type('setup-passkey-label', 'Laptop');
    await submit();
    http.expectOne({ method: 'POST', url: '/api/session/setup/passkey/options' }).flush({ challenge: 'AQID' });
    await fixture.whenStable();
    http.expectOne({ method: 'POST', url: '/api/session/setup' }).flush(null, { status: 409, statusText: 'x' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(alertText()).toContain('Set up passkey');
    expect(host.querySelector('#setup-passkey-label')).not.toBeNull();
    (host.querySelector('#setup-back-to-choice') as HTMLButtonElement).click();
    fixture.detectChanges();
    await fixture.whenStable();
    expect(host.querySelector('#setup-choose-app')).not.toBeNull();
  });

  it('stays on the authenticator for a wrong app code and goes back to the start when the waiting set-up expired', async () => {
    await toAuthenticator();
    await type('setup-totp-code', '000000');
    await submit();
    await answer(422);
    expect(alertText()).toBe('The code is wrong. Enter the current code from the app; also check that the phone' + "'" + 's clock is right.');
    expect(host.querySelector('#setup-manual-key')).not.toBeNull();

    await type('setup-totp-code', '111111');
    await submit();
    await answer(409);
    expect(alertText()).toBe('The app set-up has expired. Enter the password again.');
    expect(host.querySelector('#setup-password')).not.toBeNull();
    expect(host.querySelector('#setup-manual-key')).toBeNull();
  });

  it('says on 403 that the setup code is wrong, goes back to the code step and stays usable', async () => {
    await create(true);
    await confirmServer();
    await fill('a long enough password');
    await submit();
    await chooseApp();

    await authenticatorAnswer(403);

    expect(alertText()).toBe('This setup code does not fit. Open the current setup link from the installation; after a reset an older link no longer works.');
    expect(input('setup-code').value).toBe('abcd-efgh-jkmn-pqrs');
    expect((host.querySelector('#setup-submit') as HTMLButtonElement).disabled).toBe(false);
  });

  it('goes back to the code step with the field when the setup is refused for the code (403) at the authenticator', async () => {
    await toAuthenticator();
    await type('setup-totp-code', '123456');
    await submit();

    await answer(403);

    expect(host.querySelector('#setup-manual-key')).toBeNull();
    expect(input('setup-code')).not.toBeNull();
    expect(alertText()).toBe('This setup code does not fit. Open the current setup link from the installation; after a reset an older link no longer works.');
  });

  it('shows the wait in minutes on 429 with Retry-After, and a plain text without it', async () => {
    await create(true);
    await confirmServer();
    await fill('a long enough password');
    await submit();
    await chooseApp();

    await authenticatorAnswer(429, null, { 'Retry-After': '900' });
    expect(alertText()).toBe('Too many wrong codes. The setup is blocked for 15 min; try again afterwards.');
    expect(input('setup-code')).not.toBeNull();

    await submit();
    await codeAnswer(204);
    await fill('a long enough password');
    await submit();
    await chooseApp();
    await authenticatorAnswer(429);
    expect(alertText()).toBe('Too many wrong codes. The setup is blocked for a while; try again later.');
  });

  it('offers the sign-in when an owner exists meanwhile in the internet mode (404)', async () => {
    await create(true);
    await confirmServer();
    await fill('a long enough password');
    await submit();
    await chooseApp();

    await authenticatorAnswer(404);

    expect(alertText()).toBe('Distill is already set up. Sign in with your password.');
    expect(host.querySelector('#setup-to-login')).not.toBeNull();
  });
});