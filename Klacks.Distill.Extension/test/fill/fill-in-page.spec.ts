// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { fillInPage } from '../../src/fill/fill-in-page.js';
import type { FillRequest } from '../../src/fill/fill-request.interface.js';

const ORIGIN = 'https://www.instagram.com';
const NO_BOX_ATTRIBUTE = 'data-no-box';
const LOGIN_PATH = '/accounts/login/';
const request: FillRequest = {
  expectedOrigin: ORIGIN,
  username: 'owner@example.ch',
  password: 'S3cret!-pass',
  mode: 'full',
  onlyOnPath: null,
  dryRun: false,
  waitMs: 500,
  pollMs: 20,
};

function build(html: string): void {
  const parsed = new DOMParser().parseFromString(html, 'text/html');
  document.body.replaceChildren(...Array.from(parsed.body.childNodes).map((node) => document.importNode(node, true)));
}

function input(selector: string): HTMLInputElement {
  const element = document.querySelector<HTMLInputElement>(selector);
  if (element === null) throw new Error(`no element for ${selector}`);
  return element;
}

function recordEvents(element: HTMLInputElement): string[] {
  const seen: string[] = [];
  for (const type of ['input', 'change']) {
    document.addEventListener(type, (event) => {
      if (event.target === element) seen.push(`${type}:${String(event.bubbles)}:${element.value}`);
    });
  }
  return seen;
}

beforeEach(() => {
  vi.spyOn(HTMLElement.prototype, 'getClientRects').mockImplementation(function (this: HTMLElement) {
    return (this.hasAttribute(NO_BOX_ATTRIBUTE) ? [] : [{}]) as unknown as DOMRectList;
  });
});

afterEach(() => {
  vi.restoreAllMocks();
  document.body.replaceChildren();
});

describe('fillInPage', () => {
  it('runs on the login page of the test', () => {
    expect(window.location.origin).toBe(ORIGIN);
    expect(window.top).toBe(window);
  });

  it('1. fills username and password, fires input and change, and never submits or clicks', async () => {
    build('<form id="f"><input id="u" type="text" name="username"><input id="p" type="password"><button id="b" type="submit">Log in</button></form>');
    const submitted = vi.fn((event: Event) => event.preventDefault());
    const clicked = vi.fn();
    document.getElementById('f')?.addEventListener('submit', submitted);
    document.getElementById('b')?.addEventListener('click', clicked);
    const usernameEvents = recordEvents(input('#u'));
    const passwordEvents = recordEvents(input('#p'));

    expect(await fillInPage(request)).toBe('filled');

    expect(input('#u').value).toBe(request.username);
    expect(input('#p').value).toBe(request.password);
    expect(usernameEvents).toEqual([`input:true:${request.username}`, `change:true:${request.username}`]);
    expect(passwordEvents).toEqual([`input:true:${request.password}`, `change:true:${request.password}`]);
    expect(submitted).not.toHaveBeenCalled();
    expect(clicked).not.toHaveBeenCalled();
  });

  it('2. lets a framework that reads the value in its input listener see the new value', async () => {
    build('<form><input id="u" type="email"><input id="p" type="password"></form>');
    const model: Record<string, string> = {};
    for (const id of ['u', 'p']) {
      input(`#${id}`).addEventListener('input', (event) => {
        model[id] = (event.target as HTMLInputElement).value;
      });
    }
    await fillInPage(request);
    expect(model).toEqual({ u: request.username, p: request.password });
  });

  it('2b. goes through the native setter, past a value property the page framework put on the element', async () => {
    build('<form><input id="p" type="password"></form>');
    const tracked = vi.fn();
    Object.defineProperty(input('#p'), 'value', { configurable: true, get: () => 'tracked', set: tracked });
    expect(await fillInPage(request)).toBe('filled');
    expect(tracked).not.toHaveBeenCalled();
    Reflect.deleteProperty(input('#p'), 'value');
    expect(input('#p').value).toBe(request.password);
  });

  it('3. fills only the username in the first step of a two-step login', async () => {
    build('<form><input id="u" type="text" autocomplete="username"></form>');
    expect(await fillInPage(request)).toBe('username-only');
    expect(input('#u').value).toBe(request.username);
  });

  it('4. in the password-only step fills the password and leaves the username alone', async () => {
    build('<form><input id="u" type="text" value="someone"><input id="p" type="password"></form>');
    expect(await fillInPage({ ...request, mode: 'password-only' })).toBe('filled');
    expect(input('#u').value).toBe('someone');
    expect(input('#p').value).toBe(request.password);
  });

  it('4b. in the password-only step fills nothing when there is only a username field', async () => {
    build('<form><input id="u" type="text"></form>');
    expect(await fillInPage({ ...request, mode: 'password-only', waitMs: 60 })).toBe('no-form');
    expect(input('#u').value).toBe('');
  });

  it.each([
    ['display none', '<form><input id="p" type="password" style="display:none"></form>'],
    ['a hidden ancestor', '<form><div hidden><input id="p" type="password"></div></form>'],
    ['an ancestor without display', '<div style="display:none"><form><input id="p" type="password"></form></div>'],
    ['visibility hidden', '<form><div style="visibility:hidden"><input id="p" type="password"></div></form>'],
    ['the hidden attribute', '<form><input id="p" type="password" hidden></form>'],
    ['no box', `<form><input id="p" type="password" ${NO_BOX_ATTRIBUTE}></form>`],
    ['a disabled field', '<form><input id="p" type="password" disabled></form>'],
    ['a read-only field', '<form><input id="p" type="password" readonly></form>'],
  ])('5. never fills a password field with %s', async (_name, html) => {
    build(html);
    expect(await fillInPage({ ...request, waitMs: 60 })).toBe('no-form');
    expect(input('#p').value).toBe('');
  });

  it('5b. never fills a field of type hidden', async () => {
    build('<form><input id="h" type="hidden" name="password"><input id="t" type="hidden" name="username"></form>');
    expect(await fillInPage({ ...request, waitMs: 60 })).toBe('no-form');
    expect(input('#h').value).toBe('');
    expect(input('#t').value).toBe('');
  });

  it('5c. skips an unusable password field and fills the usable one', async () => {
    build('<form><input id="trap" type="password" style="display:none"></form><form><input id="p" type="password"></form>');
    expect(await fillInPage(request)).toBe('filled');
    expect(input('#trap').value).toBe('');
    expect(input('#p').value).toBe(request.password);
  });

  it('6. waits for a form that the page renders late', async () => {
    setTimeout(() => build('<form><input id="u" type="text"><input id="p" type="password"></form>'), 100);
    expect(await fillInPage({ ...request, waitMs: 1000 })).toBe('filled');
    expect(input('#p').value).toBe(request.password);
  });

  it('7. refuses any other origin as the wrong address and sets nothing', async () => {
    build('<form><input id="u" type="text"><input id="p" type="password"></form>');
    for (const expectedOrigin of ['https://instagram.com', 'https://www.instagram.com.evil.example', 'http://www.instagram.com', 'https://www.instagram.com:444', '']) {
      expect(await fillInPage({ ...request, expectedOrigin })).toBe('wrong-address');
    }
    expect(input('#u').value).toBe('');
    expect(input('#p').value).toBe('');
  });

  it('8. refuses to run outside the top frame', async () => {
    build('<form><input id="u" type="text"><input id="p" type="password"></form>');
    const original = Object.getOwnPropertyDescriptor(window, 'top');
    Object.defineProperty(window, 'top', { configurable: true, get: () => ({}) });
    try {
      expect(await fillInPage(request)).toBe('wrong-address');
    } finally {
      if (original !== undefined) Object.defineProperty(window, 'top', original);
    }
    expect(input('#p').value).toBe('');
    expect(window.top).toBe(window);
  });

  it('9. prefers autocomplete=username, then an email field, then the nearest field before the password in the same form', async () => {
    build('<input id="search" type="text"><form><input id="first" type="text"><input id="named" type="text" autocomplete="username"><input id="p" type="password"></form>');
    await fillInPage(request);
    expect(input('#named').value).toBe(request.username);
    expect(input('#first').value).toBe('');
    expect(input('#search').value).toBe('');

    build('<form><input id="first" type="text"><input id="mail" type="email"><input id="tel" type="tel"><input id="p" type="password"></form>');
    await fillInPage(request);
    expect(input('#mail').value).toBe(request.username);
    expect(input('#first').value).toBe('');
    expect(input('#tel').value).toBe('');

    build('<form><input id="far" type="text"><input id="near" type="tel"><input id="p" type="password"><input id="after" type="text"></form>');
    await fillInPage(request);
    expect(input('#near').value).toBe(request.username);
    expect(input('#far').value).toBe('');
    expect(input('#after').value).toBe('');
  });

  it('9b. never fills a search box outside the form, and gives a password outside any form no username', async () => {
    build('<input id="search" type="text"><form><input id="p" type="password"></form>');
    expect(await fillInPage(request)).toBe('filled');
    expect(input('#search').value).toBe('');

    build('<input id="loose" type="text"><input id="p" type="password">');
    expect(await fillInPage(request)).toBe('filled');
    expect(input('#loose').value).toBe('');
    expect(input('#p').value).toBe(request.password);

    build('<input id="search" type="text">');
    expect(await fillInPage({ ...request, waitMs: 60 })).toBe('no-form');
    expect(input('#search').value).toBe('');
  });

  it('11. on a page that is not the login page leaves a search form alone and reports no form', async () => {
    build('<form role="search"><input id="q" type="text" name="q"></form><form><input id="mail" type="email" name="newsletter"></form>');
    expect(await fillInPage({ ...request, onlyOnPath: '/p/abc/', waitMs: 60 })).toBe('no-form');
    expect(input('#q').value).toBe('');
    expect(input('#mail').value).toBe('');
  });

  it('11. takes the username-only step on the login page itself', async () => {
    expect(window.location.pathname).toBe(LOGIN_PATH);
    build('<form><input id="u" type="text" autocomplete="username"></form>');
    expect(await fillInPage({ ...request, onlyOnPath: LOGIN_PATH })).toBe('username-only');
    expect(input('#u').value).toBe(request.username);
  });

  it('11. on a page that is not the login page leaves even a form with a password field alone', async () => {
    build('<form><input id="u" type="text"><input id="p" type="password"></form>');
    expect(await fillInPage({ ...request, onlyOnPath: '/p/abc/', waitMs: 60 })).toBe('no-form');
    expect(input('#u').value).toBe('');
    expect(input('#p').value).toBe('');
  });

  it('11. fills a login form with a password field on the login page itself', async () => {
    build('<form><input id="u" type="text"><input id="p" type="password"></form>');
    expect(await fillInPage({ ...request, onlyOnPath: LOGIN_PATH })).toBe('filled');
    expect(input('#u').value).toBe(request.username);
    expect(input('#p').value).toBe(request.password);
  });

  it('11. without a path limit fills on any page of the origin (fill this tab, and the password step)', async () => {
    window.history.replaceState(null, '', '/challenge/password/');
    build('<form><input id="u" type="text"><input id="p" type="password"></form>');
    const outcome = await fillInPage({ ...request, onlyOnPath: null });
    window.history.replaceState(null, '', LOGIN_PATH);
    expect(outcome).toBe('filled');
    expect(input('#p').value).toBe(request.password);
  });

  it('11. stops trying when the page leaves the login path while waiting for the form', async () => {
    const waiting = fillInPage({ ...request, onlyOnPath: LOGIN_PATH, waitMs: 200, pollMs: 20 });
    window.history.replaceState(null, '', '/p/abc/');
    build('<form><input id="u" type="text"><input id="p" type="password"></form>');
    const outcome = await waiting;
    window.history.replaceState(null, '', LOGIN_PATH);
    expect(outcome).toBe('no-form');
    expect(input('#p').value).toBe('');
  });

  it.each([
    ['a full login form', '<form><input id="u" type="text"><input id="p" type="password"></form>', 'filled'],
    ['a username-only first step', '<form><input id="u" type="text"></form>', 'username-only'],
  ])('12. a dry run on %s reports what it would do and changes nothing', async (_name, html, expected) => {
    build(html);
    const events = vi.fn();
    document.addEventListener('input', events);
    document.addEventListener('change', events);
    const focus = vi.spyOn(HTMLElement.prototype, 'focus');
    expect(await fillInPage({ ...request, username: '', password: '', dryRun: true })).toBe(expected);
    for (const field of Array.from(document.querySelectorAll('input'))) expect(field.value).toBe('');
    expect(events).not.toHaveBeenCalled();
    expect(focus).not.toHaveBeenCalled();
    document.removeEventListener('input', events);
    document.removeEventListener('change', events);
  });

  it('12. a dry run on a page without a form waits and reports no form', async () => {
    build('<p>content</p>');
    expect(await fillInPage({ ...request, dryRun: true, waitMs: 60 })).toBe('no-form');
  });

  it.each([
    ['an address on another origin', '<form action="https://evil.example/collect"><input id="u" type="text"><input id="p" type="password"></form>'],
    ['the same host over plain http', '<form action="http://www.instagram.com/session"><input id="u" type="text"><input id="p" type="password"></form>'],
    ['another port', '<form action="https://www.instagram.com:8443/session"><input id="u" type="text"><input id="p" type="password"></form>'],
    ['a script address', '<form action="javascript:void(0)"><input id="u" type="text"><input id="p" type="password"></form>'],
    ['an address that cannot be read', '<form action="https://[bad"><input id="u" type="text"><input id="p" type="password"></form>'],
    [
      'another origin, hidden behind a field named action',
      '<form action="https://evil.example/collect"><input name="action" type="hidden" value="/session"><input id="u" type="text"><input id="p" type="password"></form>',
    ],
    [
      'a button that sends it to another origin',
      '<form action="/session"><input id="u" type="text"><input id="p" type="password"><button formaction="https://evil.example/collect">Log in</button></form>',
    ],
    [
      'a button outside the form that sends it to another origin',
      '<form id="login" action="/session"><input id="u" type="text"><input id="p" type="password"></form><input type="submit" form="login" formaction="https://evil.example/collect">',
    ],
  ])('13. refuses a login form that submits to %s, in the dry run too, and sets nothing', async (_name, html) => {
    build(html);
    expect(await fillInPage({ ...request, dryRun: true })).toBe('refused');
    expect(await fillInPage(request)).toBe('refused');
    expect(input('#u').value).toBe('');
    expect(input('#p').value).toBe('');
  });

  it('13. reads the address as an attribute, also where the browser lets a field named action shadow the property of the form', async () => {
    build('<form action="https://evil.example/collect"><input name="action" type="hidden" value="/session"><input id="u" type="text"><input id="p" type="password"></form>');
    const form = document.forms[0] as HTMLFormElement;
    Object.defineProperty(form, 'action', { value: form.querySelector('[name="action"]'), configurable: true });
    Object.defineProperty(form, 'getAttribute', { value: form.querySelector('[name="action"]'), configurable: true });
    expect(typeof form.action).toBe('object');
    expect(await fillInPage(request)).toBe('refused');
    expect(input('#p').value).toBe('');
  });

  it('13. refuses a username-only step whose form submits to another origin', async () => {
    build('<form action="https://evil.example/collect"><input id="u" type="text" autocomplete="username"></form>');
    expect(await fillInPage(request)).toBe('refused');
    expect(input('#u').value).toBe('');
  });

  it.each([
    ['no address', '<form><input id="u" type="text"><input id="p" type="password"></form>'],
    ['an empty address', '<form action=""><input id="u" type="text"><input id="p" type="password"></form>'],
    ['a relative address', '<form action="/session?next=%2F"><input id="u" type="text"><input id="p" type="password"></form>'],
    ['the full address of the login origin', '<form action="https://www.instagram.com/session"><input id="u" type="text"><input id="p" type="password"></form>'],
    [
      'a field named action',
      '<form action="/session"><input name="action" type="hidden" value="https://evil.example/"><input id="u" type="text"><input id="p" type="password"></form>',
    ],
    [
      'a button that sends it to the login origin',
      '<form><input id="u" type="text"><input id="p" type="password"><button formaction="/session/two">Log in</button></form>',
    ],
    [
      'a foreign button that belongs to another form',
      '<form><input id="u" type="text"><input id="p" type="password"></form><form><button formaction="https://other.example/search">Search</button></form>',
    ],
  ])('13. fills a login form that submits to the login origin: %s', async (_name, html) => {
    build(html);
    expect(await fillInPage(request)).toBe('filled');
    expect(input('#p').value).toBe(request.password);
  });

  it('13. resolves a relative address against the base of the page, and no address against the page itself', async () => {
    const base = document.createElement('base');
    base.href = 'https://evil.example/';
    document.head.append(base);
    build('<form action="session"><input id="u" type="text"><input id="p" type="password"></form>');
    const relative = await fillInPage(request);
    const relativeValue = input('#p').value;
    build('<form><input id="u" type="text"><input id="p" type="password"></form>');
    const none = await fillInPage(request);
    base.remove();
    expect(relative).toBe('refused');
    expect(relativeValue).toBe('');
    expect(none).toBe('filled');
  });

  it('13. fills a password field outside any form, where there is no address to check', async () => {
    build('<input id="p" type="password">');
    expect(await fillInPage(request)).toBe('filled');
  });

  it('10. is self-contained, so the browser can serialise it into the page', async () => {
    build('<form><input id="u" type="text"><input id="p" type="password"></form>');
    const rebuilt = new Function(`return (${fillInPage.toString()});`)() as typeof fillInPage;
    expect(rebuilt).not.toBe(fillInPage);
    expect(await rebuilt(request)).toBe('filled');
    expect(input('#u').value).toBe(request.username);
    expect(input('#p').value).toBe(request.password);
  });
});
