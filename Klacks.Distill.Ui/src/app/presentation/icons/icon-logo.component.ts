// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The Distill logo (the owner's drawing: a funnel with a falling drop in a ring), coloured like the sister product's logo:
 * the ring in the selection colour of the active theme, the funnel (pale) and the drop (full strength) in its standard icon colour.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';

@Component({
  selector: 'app-icon-logo',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    width="45"
    height="45"
    aria-hidden="true"
    focusable="false"
  >
    <circle class="logo-ring" cx="12" cy="12" r="10.75" fill="none" stroke-width="2.25" opacity="0.6" />
    <path class="logo-mark" opacity="0.4" d="M7.25 7.5h9.5l-3.75 4.75v3.25h-2v-3.25L7.25 7.5z" />
    <path class="logo-mark" d="M12 16.5c0 0 1 1.15 1 1.7a1 1 0 0 1-2 0c0-.55 1-1.7 1-1.7z" />
  </svg>`,
  styles: `
    :host {
      display: inline-flex;
    }

    .logo-ring {
      stroke: var(--iconSelectedColor);
    }

    .logo-mark {
      fill: var(--iconStandartColor);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconLogoComponent {}
