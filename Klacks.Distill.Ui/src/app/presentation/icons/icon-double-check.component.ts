// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two check marks, one behind the other ("all done"), painted in the current text colour. Decorative, so the control that
 * holds it carries the accessible name.
 * @param size - Width and height in pixels
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

const DEFAULT_SIZE = 22;

@Component({
  selector: 'app-icon-double-check',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    [attr.width]="size()"
    [attr.height]="size()"
    aria-hidden="true"
    focusable="false"
  >
    <g fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
      <path d="M2 12.5l4.5 4.5L15 8" />
      <path d="M11.5 16l1 1L22 7.5" />
    </g>
  </svg>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconDoubleCheckComponent {
  readonly size = input(DEFAULT_SIZE);
}
