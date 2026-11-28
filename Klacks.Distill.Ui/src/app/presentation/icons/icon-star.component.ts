// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A five-pointed star, painted in the current text colour: an outline when the thing is not the chosen one, filled when it is.
 * Decorative, so the control or text that holds it carries the accessible name.
 * @param filled - True for the filled (chosen) form
 * @param size - Width and height in pixels
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

const DEFAULT_SIZE = 18;

@Component({
  selector: 'app-icon-star',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    [attr.width]="size()"
    [attr.height]="size()"
    aria-hidden="true"
    focusable="false"
  >
    <path
      d="M12 3l2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17l-5.4 2.9 1-6.1L3.2 9.5l6.1-.9L12 3z"
      stroke="currentColor"
      stroke-width="2"
      stroke-linejoin="round"
      [attr.fill]="filled() ? 'currentColor' : 'none'"
    />
  </svg>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconStarComponent {
  readonly filled = input(false);
  readonly size = input(DEFAULT_SIZE);
}
