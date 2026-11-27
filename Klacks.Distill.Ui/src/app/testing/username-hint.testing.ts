// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { OWNER_USERNAME } from '../domain/constants/owner-username.constants';

const PASSWORD_FIELD = 'input[type="password"], input[autocomplete$="password"]';

export function expectUsernameHint(host: HTMLElement): void {
  const hint = host.querySelector('input[autocomplete="username"]') as HTMLInputElement | null;
  expect(hint, 'hidden username field').not.toBeNull();
  if (!hint) return;
  expect(hint.type).toBe('text');
  expect(hint.readOnly).toBe(true);
  expect(hint.getAttribute('tabindex')).toBe('-1');
  expect(hint.getAttribute('aria-hidden')).toBe('true');
  expect(hint.value).toBe(OWNER_USERNAME);
  expect(hint.classList.contains('visually-hidden')).toBe(true);
  expect(host.querySelectorAll('input[autocomplete="username"]').length).toBe(1);
  const firstPassword = host.querySelector(PASSWORD_FIELD) as HTMLInputElement;
  expect(hint.compareDocumentPosition(firstPassword) & Node.DOCUMENT_POSITION_FOLLOWING).toBeTruthy();
}
