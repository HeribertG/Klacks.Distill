// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Icon rail with one link per page. The label of each link is its accessible name and its tooltip.
 * @param items - The pages to link to, in display order
 */
import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { NgbTooltip } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { NavItem } from './nav-item.interface';

@Component({
  selector: 'app-nav',
  imports: [RouterLink, RouterLinkActive, NgbTooltip, FontAwesomeModule, TranslateModule],
  templateUrl: './nav.component.html',
  styleUrl: './nav.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class NavComponent {
  readonly items = input.required<readonly NavItem[]>();
}
