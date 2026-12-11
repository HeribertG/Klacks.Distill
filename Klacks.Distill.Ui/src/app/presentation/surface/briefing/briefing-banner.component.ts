// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The line at the top of the main area when the server offers the briefing: "Seit deinem letzten Besuch: N neue Notizen", with the
 * icon "Überblick" that opens the panel and the close icon that marks the briefing as seen (the server keeps that last look). It
 * shows nothing while the briefing is not offered, while the panel is open or after a point of the panel was clicked.
 */
import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { BriefingService } from '../../../application/briefing/briefing.service';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { BRIEFING_BANNER_OPEN_ID } from './briefing-ids.constants';
import { BRIEFING_ICONS } from './briefing-icons.constants';
import { BRIEFING_BANNER_KEY, BRIEFING_BANNER_ONE_KEY } from './briefing-keys.constants';

@Component({
  selector: 'app-briefing-banner',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './briefing-banner.component.html',
  styleUrl: './briefing-banner.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BriefingBannerComponent {
  protected readonly briefing = inject(BriefingService);
  protected readonly icons = BRIEFING_ICONS;
  protected readonly openId = BRIEFING_BANNER_OPEN_ID;
  protected readonly count = computed(() => this.briefing.answer()?.newCount ?? 0);
  protected readonly bannerKey = computed(() => (this.count() === 1 ? BRIEFING_BANNER_ONE_KEY : BRIEFING_BANNER_KEY));
}
