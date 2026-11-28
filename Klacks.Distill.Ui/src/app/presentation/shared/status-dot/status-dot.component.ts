// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * A small round status mark: a check (fine), an exclamation mark (warning or failed) or a dash (switched off or not read yet) in
 * a circle whose colour follows the same status. Colour is never the only carrier: the mark has its own shape, a tooltip and an
 * accessible name with the state in words (the caller passes the translated text); a decorative dot leaves the name to visible text.
 * @param dot - The status to show
 * @param label - The state in words, used as tooltip and as the accessible name
 * @param decorative - True when the state is already written out in visible text next to the dot: the dot is then hidden from screen readers, so the state is not read twice
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { StatusDot } from '../../../application/shared/status-dot.type';
import { STATUS_DOT_ICONS } from './status-dot-icons.constants';

@Component({
  selector: 'app-status-dot',
  imports: [FaIconComponent],
  template: `<span
    [class]="'status-dot dot-' + dot()"
    [attr.role]="decorative() ? null : 'img'"
    [attr.aria-label]="decorative() ? null : label()"
    [attr.aria-hidden]="decorative() ? true : null"
    [attr.title]="label()"
  >
    <fa-icon [icon]="icon()" aria-hidden="true" />
  </span>`,
  styleUrl: './status-dot.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StatusDotComponent {
  readonly dot = input.required<StatusDot>();
  readonly label = input.required<string>();
  readonly decorative = input(false);

  protected readonly icon = computed(() => STATUS_DOT_ICONS[this.dot()]);
}
