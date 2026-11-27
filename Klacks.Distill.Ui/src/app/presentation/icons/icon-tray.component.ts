// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two-tone tray icon (the page of set-aside and given-up messages; the owner's drawing), painted in the icon colours of the
 * active theme like the other nav icons.
 * @param selected - True paints it in the selection colour of the theme (its page is open), false in the standard colour
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { NavIconColorService } from './nav-icon-color.service';
import { NavIcon } from './nav-icon.interface';

@Component({
  selector: 'app-icon-tray',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    width="24"
    height="24"
    aria-hidden="true"
    focusable="false"
    [style.color]="color()"
  >
    <g fill-rule="evenodd">
      <path fill="currentColor" d="M22,15 L22,19 C22,20.1045695 21.1045695,21 20,21 L4,21 C2.8954305,21 2,20.1045695 2,19 L2,15 L6.27924078,15 L6.82339262,16.6324555 C7.09562072,17.4491398 7.8598984,18 8.72075922,18 L15.381966,18 C16.1395101,18 16.8320364,17.5719952 17.1708204,16.8944272 L18.118034,15 L22,15 Z" />
      <path fill="currentColor" opacity="0.3" d="M2.5625,13 L5.92654389,7.01947752 C6.2807805,6.38972356 6.94714834,6 7.66969497,6 L16.330305,6 C17.0528517,6 17.7192195,6.38972356 18.0734561,7.01947752 L21.4375,13 L18.118034,13 C17.3604899,13 16.6679636,13.4280048 16.3291796,14.1055728 L15.381966,16 L8.72075922,16 L8.17660738,14.3675445 C7.90437928,13.5508602 7.1401016,13 6.27924078,13 L2.5625,13 Z" />
    </g>
  </svg>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconTrayComponent implements NavIcon {
  readonly selected = input(false);

  private readonly colors = inject(NavIconColorService);

  readonly color = computed(() => (this.selected() ? this.colors.selectedColor() : this.colors.standardColor()));
}
