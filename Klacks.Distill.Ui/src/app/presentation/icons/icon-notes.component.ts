// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Two-tone notes icon (a card with a dot beside its corner; the owner's drawing), painted in the icon colours of the
 * active theme like the other nav icons.
 * @param selected - True paints it in the selection colour of the theme (its page is open), false in the standard colour
 */
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { NavIconColorService } from './nav-icon-color.service';
import { NavIcon } from './nav-icon.interface';

@Component({
  selector: 'app-icon-notes',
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
      <path fill="currentColor" d="M13.2070325,4 C13.0721672,4.47683179 13,4.97998812 13,5.5 C13,8.53756612 15.4624339,11 18.5,11 C19.0200119,11 19.5231682,10.9278328 20,10.7929675 L20,17 C20,18.6568542 18.6568542,20 17,20 L7,20 C5.34314575,20 4,18.6568542 4,17 L4,7 C4,5.34314575 5.34314575,4 7,4 L13.2070325,4 Z" />
      <circle fill="currentColor" opacity="0.3" cx="18.5" cy="5.5" r="2.5" />
    </g>
  </svg>`,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class IconNotesComponent implements NavIcon {
  readonly selected = input(false);

  private readonly colors = inject(NavIconColorService);

  readonly color = computed(() => (this.selected() ? this.colors.selectedColor() : this.colors.standardColor()));
}
