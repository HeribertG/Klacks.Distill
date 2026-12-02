// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Frame of every signed-in page: header on top, icon rail on the left (pages, and the profile at its foot), the page in the main area and the footer below. The assistant bar floats above the footer, over the foot of the main area.
 */
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { AssistantBarComponent } from '../assistant-bar/assistant-bar.component';
import { FooterComponent } from '../footer/footer.component';
import { HeaderComponent } from '../header/header.component';
import { NAV_BOTTOM_ITEMS, NAV_ITEMS } from '../nav/nav-items.constants';
import { NavComponent } from '../nav/nav.component';

@Component({
  selector: 'app-shell',
  imports: [HeaderComponent, NavComponent, FooterComponent, AssistantBarComponent, RouterOutlet],
  templateUrl: './shell.component.html',
  styleUrl: './shell.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ShellComponent {
  readonly navItems = NAV_ITEMS;
  readonly navBottomItems = NAV_BOTTOM_ITEMS;
}
