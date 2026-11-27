// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Icon rail with one link per page and a bottom group at the foot of the rail (the profile, placed like the bottom cell of
 * the sister product's rail). The label of each link is its accessible name and its tooltip.
 * @param items - The pages to link to, in display order
 * @param bottomItems - The links of the bottom group, in display order
 */
import { NgTemplateOutlet } from '@angular/common';
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { NavItem } from './nav-item.interface';

@Component({
  selector: 'app-nav',
  imports: [NgTemplateOutlet, RouterLink, RouterLinkActive, NgbTooltip, FontAwesomeModule, TranslateModule],
  templateUrl: './nav.component.html',
  styleUrl: './nav.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NavComponent {
  readonly items = input.required<readonly NavItem[]>();
  readonly bottomItems = input<readonly NavItem[]>([]);
}
