// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Icon rail with one link per page and a bottom group at the foot of the rail (the profile, placed like the bottom cell of
 * the sister product's rail). The label of each link is its accessible name and its tooltip. Each link shows the two-tone
 * icon of its page (the profile link shows the round profile picture instead of the user icon once there is one, 40 pixels wide
 * like in the sister product's rail); the icon of the open page takes the selection colour of the theme, decided by the route
 * (so back, forward and links from other pages mark the right icon), not by the last click as in the sister product.
 * @param items - The pages to link to, in display order
 * @param bottomItems - The links of the bottom group, in display order
 */
import { NgComponentOutlet, NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { NavItem } from './nav-item.interface';

@Component({
  selector: 'app-nav',
  imports: [NgTemplateOutlet, NgComponentOutlet, RouterLink, RouterLinkActive, NgbTooltip, TranslateModule],
  templateUrl: './nav.component.html',
  styleUrl: './nav.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NavComponent {
  readonly items = input.required<readonly NavItem[]>();
  readonly bottomItems = input<readonly NavItem[]>([]);
}
