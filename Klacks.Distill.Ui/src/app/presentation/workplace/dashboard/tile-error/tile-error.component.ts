// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The error of one dashboard tile: the error text in words (a status, not an alert, so a failing tile does not interrupt)
 * and a round retry icon button "Erneut laden".
 * @param errorKey - i18n key of the error text
 * @param retry - Emitted when the retry button is clicked
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { DASHBOARD_ICONS } from '../dashboard-icons.constants';

@Component({
  selector: 'app-tile-error',
  imports: [TranslateModule, FontAwesomeModule],
  template: `<div class="tile-error" role="status">
    <p class="error-text">{{ errorKey() | translate }}</p>
    <button
      type="button"
      class="icon-btn tile-retry"
      [attr.title]="'dashboard.reload' | translate"
      [attr.aria-label]="'dashboard.reload' | translate"
      (click)="retry.emit()"
    >
      <fa-icon [icon]="refreshIcon" />
    </button>
  </div>`,
  styleUrl: './tile-error.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TileErrorComponent {
  readonly errorKey = input.required<string>();
  readonly retry = output<void>();

  protected readonly refreshIcon = DASHBOARD_ICONS.refresh;
}
