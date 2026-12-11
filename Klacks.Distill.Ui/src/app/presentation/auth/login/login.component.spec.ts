// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpHeaders, provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { SessionService } from '../../../application/session/session.service';
import { BrowserPasskeyService } from '../../../infrastructure/webauthn/browser-passkey.service';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { expectPasswordManagerOptOut, expectUsernameHint } from '../../../testing/username-hint.testing';
import { LoginComponent } from './login.component';

describe('LoginComponent', () => {
  let fixture: ComponentFixture<LoginComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let navigateByUrl: ReturnType<typeof vi.spyOn>;
  let translate: TranslateService;

  let passkeyGet: ReturnType<typeof vi.fn>;

  const create = async (returnUrl?: string, passkeysEnabled = false): Promise<void> => {
    passkeyGet = vi.fn();
    TestBed.configureTestingModule({
      imports: [LoginComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: BrowserPasskeyService, useValue: { supported: () => true, get: passkeyGet, create: vi.fn() } },
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    translate = TestBed.inject(TranslateService);
    translate.use('en');
    http = TestBed.inject(HttpTestingController);
    navigateByUrl = vi.spyOn(TestBed.inject(Router), 'navigateByUrl').mockResolvedValue(true);
    TestBed.inject(SessionService).passkeysEnabled.set(passkeysEnabled);
    fixture = TestBed.createComponent(LoginComponent);
    if (returnUrl !== undefined) fixture.componentRef.setInput('returnUrl', returnUrl);
    fixture.detectChanges();
    await fixture.whenStable();
    host = fixture.nativeElement as HTMLElement;
  };

  afterEach(() => {
    http.verify();
    vi.restoreAllMocks();
  });

  const field = (): HTMLInputElement => host.querySelector('#login-password') as HTMLInputElement;
  const submitButton = (): HTMLButtonElement => host.querySelector('#login-submit') as HTMLButtonElement;
  const alertText = (): string => (host.querySelector('#login-error')?.textContent ?? '').trim();

  const type = async (value: string): Promise<void> => {
    field().value = value;
    field().dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const submit = async (): Promise<void> => {
    (host.querySelector('form') as HTMLFormElement).dispatchEvent(new Event('submit', { cancelable: true }));
    fixture.detectChanges();
    await fixture.whenStable();
  };

  const answer = async (status: number, headers?: Record<string, string>): Promise<void> => {
    http
      .expectOne({ method: 'POST', url: '/api/session/login' })
      .flush(null, { status, statusText: 'x', headers: headers ? new HttpHeaders(headers) : undefined });
    fixture.detectChanges();
    await fixture.whenStable();
  };

  it('links to the licence page, which is open without a session', async () => {
    await create();

    const link = host.querySelector('#login-licence-link') as HTMLAnchorElement;
    expect(link.getAttribute('href')).toBe('/licence');
    expect(link.textContent).toContain('AGPL-3.0-only');
  });

  it('links to the imprint and the privacy page', async () => {
    await create();

    expect((host.querySelector('#login-imprint-link') as HTMLAnchorElement).getAttribute('href')).toBe('/imprint');
    expect((host.querySelector('#login-privacy-link') as HTMLAnchorElement).getAttribute('href')).toBe('/privacy');
  });

  it('labels the field, asks the browser for the stored password and puts the focus into it', async () => {
    await create();

    expect(host.querySelector('label[for="login-password"]')?.textContent?.trim()).toBe('Password');
    expect(field().getAttribute('autocomplete')).toBe('current-password');
    expect(field().getAttribute('maxlength')).toBe('128');
    expect(document.activeElement === field() || field().hasAttribute('ngbautofocus')).toBe(true);
    expect(host.querySelector('#login-error')?.getAttribute('role')).toBe('alert');
  });

  it('offers password managers a hidden, read-only user name field and keeps the request body unchanged', async () => {
    await create();
    expectUsernameHint(host);
    expectPasswordManagerOptOut(host, false);
    await type('correct horse battery');

    await submit();

    expect(http.expectOne({ method: 'POST', url: '/api/session/login' }).request.body).toEqual({ password: 'correct horse battery' });
  });

  it('shows "enter your password" for an empty field and sends nothing', async () => {
    await create();

    await submit();

    expect(alertText()).toBe('Enter your password.');
    http.expectNone('/api/session/login');
  });

  it('sends the password and empties the field before the answer arrives', async () => {
    await create();
    await type('correct horse battery');

    await submit();

    const request = http.expectOne({ method: 'POST', url: '/api/session/login' });
    expect(request.request.body).toEqual({ password: 'correct horse battery' });
    expect(fixture.componentInstance.password()).toBe('');
    expect(field().value).toBe('');
    expect(submitButton().disabled).toBe(true);
    request.flush(null, { status: 204, statusText: 'No Content' });
  });

  it.each([
    [undefined, '/dashboard'],
    ['/mailboxes', '/mailboxes'],
    ['/notes?importance=4', '/notes?importance=4'],
    ['//evil.example', '/dashboard'],
    ['/%2F%2Fevil.example', '/dashboard'],
    ['/login', '/dashboard'],
  ])('opens the safe target after sign-in (returnUrl %j → %s)', async (returnUrl, target) => {
    await create(returnUrl);
    await type('correct horse battery');
    await submit();

    await answer(204);

    expect(navigateByUrl).toHaveBeenCalledWith(target);
  });

  it('says the password is wrong on 401, stays on the page and re-enables the button', async () => {
    await create();
    await type('wrong one');
    await submit();

    await answer(401);

    expect(alertText()).toBe('The password is not correct.');
    expect(field().getAttribute('aria-invalid')).toBe('true');
    expect(field().getAttribute('aria-describedby')).toBe('login-error');
    expect(navigateByUrl).not.toHaveBeenCalled();
    expect(submitButton().disabled).toBe(false);
    expect(field().value).toBe('');
  });

  it('shows the wait from Retry-After in whole minutes on 429, and no retry button', async () => {
    await create();
    await type('any');
    await submit();

    await answer(429, { 'Retry-After': '287' });

    expect(alertText()).toBe(translate.instant('login.error.locked', { minutes: 5 }));
    expect(host.querySelector('.alert button')).toBeNull();
  });

  it('shows at least one minute for a short lock', async () => {
    await create();
    await type('any');
    await submit();

    await answer(429, { 'Retry-After': '1' });

    expect(alertText()).toBe(translate.instant('login.error.locked', { minutes: 1 }));
  });

  it('shows "wait a few minutes" on 429 without a usable Retry-After', async () => {
    await create();
    await type('any');
    await submit();

    await answer(429);

    expect(alertText()).toBe('Too many wrong attempts. Please wait a few minutes and try again.');
  });

  it('opens the setup on 409 (no owner yet)', async () => {
    await create();
    await type('any');
    await submit();

    await answer(409);

    expect(navigateByUrl).toHaveBeenCalledWith('/setup');
  });

  it.each([
    [0, 'errors.unreachable'],
    [500, 'errors.generic'],
    [403, 'errors.generic'],
    [413, 'errors.generic'],
  ])('maps status %i to %s and stays usable', async (status, key) => {
    await create();
    await type('any');
    await submit();

    await answer(status);

    expect(alertText()).toBe(translate.instant(key));
    expect(submitButton().disabled).toBe(false);
    expect(field().value).toBe('');
  });

  it('shows "not reachable" with a retry, and the retry opens the setup when no owner exists', async () => {
    await create();
    TestBed.inject(SessionService).checkFailed.set(true);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(host.querySelector('.alert')?.textContent).toContain('Distill cannot be reached.');
    (host.querySelector('.alert button') as HTMLButtonElement).click();
    http.expectOne('/api/session').flush({ state: 'SetupRequired', passwordMinLength: 12, passwordMaxLength: 128 });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(navigateByUrl).toHaveBeenCalledWith('/setup');
    expect(host.querySelector('.alert')).toBeNull();
  });

  it('opens the requested page when the retry finds a session', async () => {
    await create('/mailboxes');
    TestBed.inject(SessionService).checkFailed.set(true);
    fixture.detectChanges();

    (host.querySelector('.alert button') as HTMLButtonElement).click();
    http.expectOne('/api/session').flush({ state: 'SignedIn', passwordMinLength: 12, passwordMaxLength: 128 });

    expect(navigateByUrl).toHaveBeenCalledWith('/mailboxes');
  });

  it('sends no second request while the first one runs', async () => {
    await create();
    await type('correct horse battery');
    await submit();
    await type('correct horse battery');

    await submit();

    const requests = http.match('/api/session/login');
    expect(requests.length).toBe(1);
    requests[0].flush(null, { status: 204, statusText: 'No Content' });
  });
  describe('second factor', () => {
    const code = (): HTMLInputElement => host.querySelector('#login-code') as HTMLInputElement;
    const typeCode = async (value: string): Promise<void> => {
      code().value = value;
      code().dispatchEvent(new Event('input'));
      fixture.detectChanges();
      await fixture.whenStable();
    };
    const toCodeStep = async (): Promise<void> => {
      await create();
      TestBed.inject(SessionService).secondFactorRequired.set(true);
      await type('correct horse battery');
      await submit();
    };

    it('asks for the app code in a second step without sending the password alone, then sends both in one request', async () => {
      await toCodeStep();

      http.expectNone('/api/session/login');
      expect(field()).toBeNull();
      expect(code().getAttribute('inputmode')).toBe('numeric');
      expect(code().getAttribute('autocomplete')).toBe('one-time-code');
      await typeCode('123456');
      await submit();

      const request = http.expectOne({ method: 'POST', url: '/api/session/login' });
      expect(request.request.body).toEqual({ password: 'correct horse battery', totpCode: '123456' });
      request.flush(null, { status: 204, statusText: 'No Content' });
      await fixture.whenStable();
      expect(navigateByUrl).toHaveBeenCalledWith('/dashboard');
    });

    it('sends a recovery code instead after the switch', async () => {
      await toCodeStep();
      (host.querySelector('#login-switch-code') as HTMLButtonElement).click();
      fixture.detectChanges();
      await fixture.whenStable();
      expect(code().getAttribute('inputmode')).toBeNull();
      await typeCode('abcde-fgh23');
      await submit();

      const request = http.expectOne({ method: 'POST', url: '/api/session/login' });
      expect(request.request.body).toEqual({ password: 'correct horse battery', recoveryCode: 'abcde-fgh23' });
      request.flush(null, { status: 204, statusText: 'No Content' });
    });

    it('goes back to the password with one message for a wrong password or code, and forgets the password', async () => {
      await toCodeStep();
      await typeCode('123456');
      await submit();

      await answer(401);

      expect(alertText()).toBe('The password or the code is wrong. Please enter both again.');
      expect(field()).not.toBeNull();
      expect(field().value).toBe('');
    });

    it('asks for nothing but the code when the password step finds the code missing (400) and keeps the password for it', async () => {
      await create();
      await type('correct horse battery');
      await submit();
      await answer(400);

      expect(code()).not.toBeNull();
      expect(alertText()).toBe('');
      await typeCode('654321');
      await submit();
      const request = http.expectOne({ method: 'POST', url: '/api/session/login' });
      expect(request.request.body).toEqual({ password: 'correct horse battery', totpCode: '654321' });
      request.flush(null, { status: 204, statusText: 'No Content' });
    });

    it('forgets the password on Back', async () => {
      await toCodeStep();
      (host.querySelector('#login-back') as HTMLButtonElement).click();
      fixture.detectChanges();
      await fixture.whenStable();

      expect(field()).not.toBeNull();
      await type('');
      await submit();
      expect(alertText()).toBe('Enter your password.');
      http.expectNone('/api/session/login');
    });
  });

  it('offers no cancel of announced changes, also when the sign-in needs the authenticator', async () => {
    await create(undefined, true);
    TestBed.inject(SessionService).secondFactorRequired.set(true);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(host.querySelector('#login-cancel-pending')).toBeNull();
    expect(host.textContent).not.toContain('Cancel announced changes');
  });

  it('offers the passkey sign-in only when the API offers passkeys', async () => {
    await create();
    expect(host.querySelector('#login-passkey')).toBeNull();
    TestBed.resetTestingModule();

    await create(undefined, true);
    expect((host.querySelector('#login-passkey')?.textContent ?? '').trim()).toBe('Sign in with passkey');
  });

  it('offers the passkey in the code step too, with a line for an owner without the app, and forgets the password', async () => {
    await create(undefined, true);
    TestBed.inject(SessionService).secondFactorRequired.set(true);
    await type('correct horse battery');
    await submit();

    expect((host.querySelector('#login-passkey-instead')?.textContent ?? '').trim()).toBe('No authenticator app set up? Sign in with your passkey.');
    passkeyGet.mockResolvedValue({ id: 'AQ', rawId: 'AQ', type: 'public-key', response: {}, clientExtensionResults: {} });
    (host.querySelector('#login-passkey') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/session/passkey/options' }).flush({ challenge: 'AQID' });
    await fixture.whenStable();
    const signIn = http.expectOne({ method: 'POST', url: '/api/session/passkey' });
    expect(JSON.stringify(signIn.request.body)).not.toContain('correct horse battery');
    signIn.flush(null);
    await fixture.whenStable();
    http.expectNone('/api/session/login');
  });

  it('signs in with a passkey and opens the start page', async () => {
    await create(undefined, true);
    passkeyGet.mockResolvedValue({ id: 'AQ', rawId: 'AQ', type: 'public-key', response: {}, clientExtensionResults: {} });

    (host.querySelector('#login-passkey') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/session/passkey/options' }).flush({ challenge: 'AQID' });
    await fixture.whenStable();
    http.expectOne({ method: 'POST', url: '/api/session/passkey' }).flush(null);
    await fixture.whenStable();

    expect(TestBed.inject(SessionService).state()).toBe('SignedIn');
    expect(navigateByUrl).toHaveBeenCalled();
  });

  it('says so when Distill refused the passkey', async () => {
    await create(undefined, true);
    passkeyGet.mockResolvedValue({ id: 'AQ', rawId: 'AQ', type: 'public-key', response: {}, clientExtensionResults: {} });

    (host.querySelector('#login-passkey') as HTMLButtonElement).click();
    http.expectOne({ method: 'POST', url: '/api/session/passkey/options' }).flush({ challenge: 'AQID' });
    await fixture.whenStable();
    http.expectOne({ method: 'POST', url: '/api/session/passkey' }).flush(null, { status: 401, statusText: 'x' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(alertText()).toBe('Distill did not accept this passkey.');
  });
});