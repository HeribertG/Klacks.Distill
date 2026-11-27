// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OWNER_USERNAME } from '../domain/constants/owner-username.constants';

const PASSWORD_FIELD = 'input[type="password"], input[autocomplete$="password"]';
const OPT_OUT_ATTRIBUTES: Readonly<Record<string, string>> = {
  'data-1p-ignore': '',
  'data-lpignore': 'true',
  'data-bwignore': '',
  'data-form-type': 'other',
};

export function expectUsernameHint(host: HTMLElement, expectedValue: string = OWNER_USERNAME): void {
  const hint = host.querySelector('input[autocomplete="username"]') as HTMLInputElement | null;
  expect(hint, 'hidden username field').not.toBeNull();
  if (!hint) return;
  expect(hint.type).toBe('text');
  expect(hint.readOnly).toBe(true);
  expect(hint.getAttribute('tabindex')).toBe('-1');
  expect(hint.getAttribute('aria-hidden')).toBe('true');
  expect(hint.value).toBe(expectedValue);
  expect(hint.classList.contains('visually-hidden')).toBe(true);
  expect(host.querySelectorAll('input[autocomplete="username"]').length).toBe(1);
  const firstPassword = host.querySelector(PASSWORD_FIELD) as HTMLInputElement;
  expect(hint.compareDocumentPosition(firstPassword) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
}

export function expectPasswordManagerOptOut(host: HTMLElement, optedOut: boolean): void {
  const fields = Array.from(host.querySelectorAll<HTMLInputElement>('input[type="password"], input[autocomplete="new-password"]'));
  expect(fields.length, 'secret fields').toBeGreaterThan(0);
  for (const field of fields) {
    for (const [name, value] of Object.entries(OPT_OUT_ATTRIBUTES)) {
      if (optedOut) {
        expect(field.getAttribute(name), `${name} on #${field.id}`).toBe(value);
      } else {
        expect(field.hasAttribute(name), `${name} on #${field.id}`).toBe(false);
      }
    }
  }
}
