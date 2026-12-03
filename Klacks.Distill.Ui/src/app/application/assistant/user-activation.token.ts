// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether the owner has already acted on this page (a click or a key, such as the click on "Sign in"): the sticky user
 * activation of the browser. Without it the browser keeps the audio closed, so the start greeting is not read by itself. A browser
 * that has no user activation (Safari, older browsers) counts as "no activation". Specs replace it to test both ways.
 */
import { InjectionToken } from '@angular/core';

export const USER_ACTIVATION = new InjectionToken<() => boolean>('USER_ACTIVATION', {
  providedIn: 'root',
  factory: () => () => globalThis.navigator?.userActivation?.hasBeenActive === true,
});
