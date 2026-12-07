// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Leads the owner from the start greeting to a first step: lead opens the settings page at the section of the step and leaves the
 * target for the page, which scrolls to it, highlights its card briefly, focuses its control and then clears the target. The
 * target is a signal, so the page also follows it when it is already open at the same fragment (the router then does not navigate).
 * @param target - The place the settings page still has to show, null when there is none
 */
import { inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { AppPaths } from '../../domain/constants/app-paths.constants';
import { FIRST_STEP_GUIDE_TARGETS } from '../../domain/constants/first-step-guide.constants';
import { FirstStepGuideTarget } from '../../domain/models/assistant/first-step-guide-target.interface';
import { GuidedFirstStep } from '../../domain/models/assistant/guided-first-step.type';

@Injectable({ providedIn: 'root' })
export class FirstStepGuideService {
  private readonly router = inject(Router);
  private readonly pending = signal<FirstStepGuideTarget | null>(null);

  readonly target = this.pending.asReadonly();

  lead(step: GuidedFirstStep): void {
    const target = FIRST_STEP_GUIDE_TARGETS[step];
    this.pending.set(target);
    void this.router.navigate([`/${AppPaths.SETTINGS}`], { fragment: target.fragment });
  }

  clear(): void {
    this.pending.set(null);
  }
}
