// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Three lines with a dot each (all notes). Painted in the current text colour; decorative, so the control that holds it carries the accessible name.
 * @param size - Width and height in pixels
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

const DEFAULT_SIZE = 22;

@Component({
  selector: 'app-icon-list',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    [attr.width]="size()"
    [attr.height]="size()"
    aria-hidden="true"
    focusable="false"
  >
    <g fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
      <path d="M9 6h11" />
      <path d="M9 12h11" />
      <path d="M9 18h11" />
      <path d="M4 6h.01" />
      <path d="M4 12h.01" />
      <path d="M4 18h.01" />
    </g>
  </svg>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconListComponent {
  readonly size = input(DEFAULT_SIZE);
}
