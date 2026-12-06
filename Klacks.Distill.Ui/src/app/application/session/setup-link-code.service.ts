// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Keeps the setup code of the setup link (/setup#code=…) out of the address before the router starts: capture() runs as an app
 * initializer, reads the fragment of the setup page, removes it at once with replaceState (so neither the router, the address bar,
 * the history nor a bookmark ever holds the code) and keeps a valid code in memory; take() hands it to the setup page once and forgets
 * it. Fragments of other pages stay untouched.
 */
import { PlatformLocation } from '@angular/common';
import { inject, Injectable } from '@angular/core';
import { SETUP_URL } from '../../domain/constants/app-paths.constants';
import { hasSetupCodeFragment, setupCodeFromFragment } from '../../domain/helpers/setup-code-fragment.helper';

@Injectable({ providedIn: 'root' })
export class SetupLinkCodeService {
  private readonly platform = inject(PlatformLocation);
  private code: string | null = null;

  capture(): void {
    const hash = this.platform.hash;
    if (!this.platform.pathname.endsWith(SETUP_URL) || !hasSetupCodeFragment(hash)) return;
    this.platform.replaceState(this.platform.getState(), '', this.platform.pathname + this.platform.search);
    this.code = setupCodeFromFragment(hash);
  }

  take(): string | null {
    const code = this.code;
    this.code = null;
    return code;
  }
}
