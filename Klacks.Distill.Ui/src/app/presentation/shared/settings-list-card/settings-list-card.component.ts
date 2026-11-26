// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card with a headline, a scrollable list of projected rows and an optional add button.
 * @param headline - Pre-translated headline of the card
 * @param addLabel - Pre-translated label of the add button
 * @param showAddButton - Shows the add button when true
 * @param showHeader - Shows the projected table header slot when true
 * @param idPrefix - Prefix of the DOM ids inside the card
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';

@Component({
  selector: 'app-settings-list-card',
  templateUrl: './settings-list-card.component.html',
  styleUrls: ['./settings-list-card.component.scss'],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsListCardComponent {
  readonly headline = input('');
  readonly addLabel = input('');
  readonly showAddButton = input(true);
  readonly showHeader = input(false);
  readonly idPrefix = input('settings-list');
  readonly addClick = output<void>();

  onAddClick(): void {
    this.addClick.emit();
  }
}
