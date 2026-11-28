// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * "Open in a new place" icon (an arrow leaving a box), painted in the current text colour; decorative, so the control
 * that holds it carries the accessible name.
 * @param size - Width and height in pixels
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';

const DEFAULT_SIZE = 22;

@Component({
  selector: 'app-icon-open-external',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    [attr.width]="size()"
    [attr.height]="size()"
    aria-hidden="true"
    focusable="false"
  >
    <g fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round">
      <path d="M14 4h6v6" />
      <path d="M20 4l-9 9" />
      <path d="M18 14v5a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h5" />
    </g>
  </svg>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconOpenExternalComponent {
  readonly size = input(DEFAULT_SIZE);
}
