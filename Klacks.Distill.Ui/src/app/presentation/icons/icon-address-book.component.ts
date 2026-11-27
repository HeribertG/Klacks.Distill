// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two-tone address book (the mailboxes page) icon of the sister product's nav rail, painted in the icon colours of the active theme.
 * @param selected - True paints it in the selection colour of the theme (its page is open), false in the standard colour
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { NavIconColorService } from './nav-icon-color.service';
import { NavIcon } from './nav-icon.interface';

@Component({
  selector: 'app-icon-address-book',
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
      <path opacity="0.3" fill="currentColor" d="M18,2 L20,2 C21.6568542,2 23,3.34314575 23,5 L23,19 C23,20.6568542 21.6568542,22 20,22 L18,22 L18,2 Z" />
      <path fill="currentColor" d="M5,2 L17,2 C18.6568542,2 20,3.34314575 20,5 L20,19 C20,20.6568542 18.6568542,22 17,22 L5,22 C4.44771525,22 4,21.5522847 4,21 L4,3 C4,2.44771525 4.44771525,2 5,2 Z M12,11 C13.1045695,11 14,10.1045695 14,9 C14,7.8954305 13.1045695,7 12,7 C10.8954305,7 10,7.8954305 10,9 C10,10.1045695 10.8954305,11 12,11 Z M7.00036205,16.4995035 C6.98863236,16.6619875 7.26484009,17 7.4041679,17 C11.463736,17 14.5228466,17 16.5815,17 C16.9988413,17 17.0053266,16.6221713 16.9988413,16.5 C16.8360465,13.4332455 14.6506758,12 11.9907452,12 C9.36772908,12 7.21569918,13.5165724 7.00036205,16.4995035 Z" />
    </g>
  </svg>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconAddressBookComponent implements NavIcon {
  readonly selected = input(false);

  private readonly colors = inject(NavIconColorService);

  readonly color = computed(() => (this.selected() ? this.colors.selectedColor() : this.colors.standardColor()));
}
