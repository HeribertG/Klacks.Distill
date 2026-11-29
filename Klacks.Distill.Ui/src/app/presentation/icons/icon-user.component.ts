// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two-tone user (the profile page) icon of the sister product's nav rail, painted in the icon colours of the active theme.
 * @param selected - True paints it in the selection colour of the theme (its page is open), false in the standard colour
 * @param size - Width and height in pixels (default 24, the size in the nav rail)
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { NavIconColorService } from './nav-icon-color.service';
import { NavIcon } from './nav-icon.interface';

const DEFAULT_ICON_PIXELS = 24;

@Component({
  selector: 'app-icon-user',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 26 26"
    [attr.width]="size()"
    [attr.height]="size()"
    aria-hidden="true"
    focusable="false"
    [style.color]="color()"
  >
    <g transform="translate(1, 1)" fill-rule="evenodd">
      <path opacity="0.3" fill="currentColor" d="M12,11 C9.790861,11 8,9.209139 8,7 C8,4.790861 9.790861,3 12,3 C14.209139,3 16,4.790861 16,7 C16,9.209139 14.209139,11 12,11 Z" />
      <path fill="currentColor" d="M3.00065168,20.1992055 C3.38825852,15.4265159 7.26191235,13 11.9833413,13 C16.7712164,13 20.7048837,15.2931929 20.9979143,20.2 C21.0095879,20.3954741 20.9979143,21 20.2466999,21 C16.541124,21 11.0347247,21 3.72750223,21 C3.47671215,21 2.97953825,20.45918 3.00065168,20.1992055 Z" />
    </g>
  </svg>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconUserComponent implements NavIcon {
  readonly selected = input(false);
  readonly size = input(DEFAULT_ICON_PIXELS);

  private readonly colors = inject(NavIconColorService);

  readonly color = computed(() => (this.selected() ? this.colors.selectedColor() : this.colors.standardColor()));
}
