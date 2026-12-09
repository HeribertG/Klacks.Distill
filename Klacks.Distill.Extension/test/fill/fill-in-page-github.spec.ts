// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only
// @vitest-environment-options {"url": "https://github.com/login"}

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fillInPage } from '../../src/fill/fill-in-page.js';
import type { FillRequest } from '../../src/fill/fill-request.interface.js';

const GITHUB_LOGIN_FORM = `
<div class="application-main"><main><div id="login" class="auth-form px-3">
<form data-turbo="false" action="/session" accept-charset="UTF-8" method="post">
  <input type="hidden" name="authenticity_token" value="token" autocomplete="off" />
  <div class="auth-form-header p-0"><h1>Sign in to GitHub</h1></div>
  <div id="js-flash-container" class="flash-container" data-turbo-replace></div>
  <div class="flash js-transform-notice" hidden><button class="flash-close js-flash-close" type="button">x</button></div>
  <div class="auth-form-body mt-3">
    <input type="hidden" name="add_account" id="add_account" autocomplete="off" class="form-control" />
    <label for="login_field">Username or email address</label>
    <input type="text" name="login" id="login_field" class="form-control input-block js-login-field" autocapitalize="off"
      autocorrect="off" autocomplete="username" autofocus="autofocus" required="required" />
    <div class="position-relative">
      <label for="password">Password</label>
      <input type="password" name="password" id="password" class="form-control form-control input-block js-password-field"
        autocomplete="current-password" required="required" />
      <input type="hidden" name="webauthn-conditional" value="undefined" />
      <input type="hidden" class="js-support" name="javascript-support" value="unknown" />
      <input type="hidden" class="js-webauthn-support" name="webauthn-support" value="unknown" />
      <input type="hidden" name="return_to" id="return_to" value="https://github.com/login" autocomplete="off" class="form-control" />
      <input type="text" name="required_field_c0a1" hidden="hidden" class="form-control" />
      <input type="hidden" name="timestamp" value="1" autocomplete="off" class="form-control" />
      <input type="submit" name="commit" value="Sign in" class="btn btn-primary btn-block js-sign-in-button" data-disable-with="Signing in…" />
      <a class="label-link position-absolute top-0 right-0" tabindex="0" href="/password_reset">Forgot password?</a>
    </div>
  </div>
</form>
<div class="login-callout mt-3"><webauthn-status class="js-webauthn-login-section">
  <form data-turbo="false" action="/session" accept-charset="UTF-8" method="post">
    <input type="hidden" name="authenticity_token" value="token" autocomplete="off" />
    <button type="submit" class="btn-link js-webauthn-confirm-button">Sign in with a passkey</button>
  </form>
</webauthn-status></div>
</div></main></div>`;

const request: FillRequest = {
  expectedOrigin: 'https://github.com',
  username: 'octo-owner',
  password: 'S3cret!-pass',
  mode: 'full',
  onlyOnPath: null,
  dryRun: false,
  waitMs: 200,
  pollMs: 20,
};

beforeEach(() => {
  vi.spyOn(HTMLElement.prototype, 'getClientRects').mockImplementation(function (this: HTMLElement) {
    return [{}] as unknown as DOMRectList;
  });
  const parsed = new DOMParser().parseFromString(GITHUB_LOGIN_FORM, 'text/html');
  document.body.replaceChildren(...Array.from(parsed.body.childNodes).map((node) => document.importNode(node, true)));
});

afterEach(() => {
  vi.restoreAllMocks();
  document.body.replaceChildren();
});

describe('fillInPage on the GitHub login page', () => {
  it('fills user name and password into the login form with the action /session', async () => {
    expect(window.location.origin).toBe('https://github.com');
    expect(await fillInPage(request)).toBe('filled');
    expect(document.querySelector<HTMLInputElement>('#login_field')?.value).toBe('octo-owner');
    expect(document.querySelector<HTMLInputElement>('#password')?.value).toBe('S3cret!-pass');
    expect(document.querySelector<HTMLInputElement>('[name="required_field_c0a1"]')?.value).toBe('');
  });
});
