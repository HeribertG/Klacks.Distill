// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The icon command that opens the briefing panel at any time (next to the title of the notes page); its tooltip says what it shows.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { BriefingService } from '../../../application/briefing/briefing.service';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { BRIEFING_OPEN_ID } from './briefing-ids.constants';
import { BRIEFING_ICONS } from './briefing-icons.constants';

@Component({
  selector: 'app-briefing-open-command',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective],
  template: `
    <button
      appIconCommand
      type="button"
      [id]="openId"
      [label]="'notes.briefing.open-hint' | translate"
      [attr.aria-expanded]="briefing.panelOpen()"
      aria-controls="briefing-panel"
      (click)="briefing.openPanel()"
    >
      <fa-icon [icon]="icons.open" aria-hidden="true" />
    </button>
  `,
  styleUrl: './briefing-open-command.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class BriefingOpenCommandComponent {
  protected readonly briefing = inject(BriefingService);
  protected readonly icons = BRIEFING_ICONS;
  protected readonly openId = BRIEFING_OPEN_ID;
}
