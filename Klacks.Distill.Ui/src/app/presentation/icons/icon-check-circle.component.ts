// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A check mark in a circle, painted in the current text colour: an outline when the thing is not done, a filled circle with
 * the check cut out when it is. Decorative, so the control that holds it carries the accessible name.
 * @param filled - True for the filled (done) form
 * @param size - Width and height in pixels
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

const DEFAULT_SIZE = 22;

@Component({
  selector: 'app-icon-check-circle',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    [attr.width]="size()"
    [attr.height]="size()"
    aria-hidden="true"
    focusable="false"
  >
    <circle cx="12" cy="12" r="9" stroke="currentColor" stroke-width="2" [attr.fill]="filled() ? 'currentColor' : 'none'" />
    <path
      class="check"
      [class.cut-out]="filled()"
      d="M8 12.5l2.5 2.5L16 9.5"
      fill="none"
      stroke-width="2"
      stroke-linecap="round"
      stroke-linejoin="round"
    />
  </svg>`,
  styles: `
    .check {
      stroke: currentColor;
    }

    .check.cut-out {
      stroke: var(--backgroundColorCard);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconCheckCircleComponent {
  readonly filled = input(false);
  readonly size = input(DEFAULT_SIZE);
}
