// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps password managers from offering to fill or store an input that is not the Distill sign-in: a key or a token of another
 * service. It sets autocomplete="new-password" (as the shared password input does: the built-in manager of Chrome and Edge ignores
 * "off" on a password field) and the opt-outs the common managers read (1Password data-1p-ignore, LastPass data-lpignore,
 * Bitwarden data-bwignore, the generic data-form-type). The sign-in, setup and password-change forms must not use it, they keep
 * their proper autocomplete: `<input type="password" appNoAutofill />`. The shared password input has its own switch for the same
 * attributes (passwordManagerOptOut).
 */
import { Directive } from '@angular/core';

@Directive({
  selector: 'input[appNoAutofill]',
  host: {
    autocomplete: 'new-password',
    'data-1p-ignore': '',
    'data-lpignore': 'true',
    'data-bwignore': '',
    'data-form-type': 'other',
  },
})
export class NoAutofillDirective {}
