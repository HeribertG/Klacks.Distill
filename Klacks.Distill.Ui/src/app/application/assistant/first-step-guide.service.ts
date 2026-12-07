// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Leads the owner from the start greeting to a first step: lead opens the settings page at the fragment of the step and leaves
 * that fragment for the page, which scrolls to it, highlights and focuses its target and then clears it. The fragment is a signal,
 * so the page also follows it when it is already open at the same fragment (the router then skips the navigation). A navigation
 * that is refused or fails and does not leave the page at that place clears the fragment, so it is never taken up later.
 * @param target - The fragment the settings page still has to show, null when there is none
 */
import { inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppPaths } from '../../domain/constants/app-paths.constants';
import { FIRST_STEP_GUIDE_FRAGMENTS } from '../../domain/constants/first-step-guide.constants';
import { GuidedFirstStep } from '../../domain/models/assistant/guided-first-step.type';

@Injectable({ providedIn: 'root' })
export class FirstStepGuideService {
  private readonly router = inject(Router);
  private readonly pending = signal<string | null>(null);

  readonly target = this.pending.asReadonly();

  lead(step: GuidedFirstStep): void {
    const fragment = FIRST_STEP_GUIDE_FRAGMENTS[step];
    const url = this.router.serializeUrl(this.router.createUrlTree([`/${AppPaths.SETTINGS}`], { fragment }));
    this.pending.set(fragment);
    this.router.navigateByUrl(url).then(
      (navigated) => this.clearUnlessAt(navigated, url),
      () => this.clearUnlessAt(false, url),
    );
  }

  clear(): void {
    this.pending.set(null);
  }

  private clearUnlessAt(navigated: boolean, url: string): void {
    if (!navigated && this.router.url !== url) this.clear();
  }
}
