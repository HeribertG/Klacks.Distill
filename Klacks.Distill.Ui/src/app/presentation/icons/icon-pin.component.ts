// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A push pin, painted in the current text colour: an outline when the thing is not pinned, filled when it is. Decorative, so
 * the control that holds it carries the accessible name.
 * @param filled - True for the filled (pinned) form
 * @param size - Width and height in pixels
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

const DEFAULT_SIZE = 22;

@Component({
  selector: 'app-icon-pin',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    [attr.width]="size()"
    [attr.height]="size()"
    aria-hidden="true"
    focusable="false"
  >
    <g stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
      <path d="M9 3h6l-1 6 3 3v2H7v-2l3-3-1-6z" [attr.fill]="filled() ? 'currentColor' : 'none'" />
      <path d="M12 14v7" fill="none" />
    </g>
  </svg>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconPinComponent {
  readonly filled = input(false);
  readonly size = input(DEFAULT_SIZE);
}
