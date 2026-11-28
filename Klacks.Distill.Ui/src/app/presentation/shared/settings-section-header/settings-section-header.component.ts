// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Collapsible section header of the settings page: the translated section title in capitals with a line below and an arrow that
 * shows whether the section is open. The header is a level-2 heading (for heading navigation) that holds one real button (Enter and Space work as on any button); the page keeps
 * which sections are open and shows or hides the section body that the header controls.
 * @param titleKey - Translation key of the section title
 * @param expanded - Whether the section below the header is currently open
 * @param controls - Id of the section body this header opens and closes (for aria-controls)
 * @param toggled - Emits when the header is activated
 */
import { ChangeDetectionStrategy, Component, input, output } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faAngleDown, faAngleRight } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'app-settings-section-header',
  imports: [TranslateModule, FaIconComponent],
  templateUrl: './settings-section-header.component.html',
  styleUrl: './settings-section-header.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsSectionHeaderComponent {
  readonly titleKey = input.required<string>();
  readonly expanded = input.required<boolean>();
  readonly controls = input.required<string>();
  readonly toggled = output<void>();

  protected readonly angleDown = faAngleDown;
  protected readonly angleRight = faAngleRight;
}
