// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The icon of an account (one of the twelve the owner chose; the default of its kind when it has none), drawn two-tone in
 * the standard icon colour of the active theme like the nav icons: a pale area (30 %) and a full part. Decorative: the
 * account name next to it carries the meaning.
 * @param iconKey - The icon key of the account; null or an unknown key shows the default of the kind
 * @param kind - The kind of the account, for the default icon
 * @param size - Width and height in pixels
 */
import { ChangeDetectionStrategy, Component, computed, input } from '@angular/core';
import { shownAccountIconKey } from '../../../domain/helpers/account-icon.helper';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { ACCOUNT_ICON_SHAPES } from './account-icon-shapes.constants';

const PALE_OPACITY = 0.3;
const DEFAULT_SIZE = 20;

@Component({
  selector: 'app-account-icon',
  template: `<svg
    xmlns="http://www.w3.org/2000/svg"
    viewBox="0 0 24 24"
    [attr.width]="size()"
    [attr.height]="size()"
    [attr.data-icon]="key()"
    aria-hidden="true"
    focusable="false"
    fill="currentColor"
  >
    @for (shape of shapes(); track $index) {
      @if ('path' in shape) {
        <path [attr.d]="shape.path" [attr.opacity]="shape.pale ? paleOpacity : null" [attr.fill-rule]="shape.evenOdd ? 'evenodd' : null" />
      } @else {
        <circle [attr.cx]="shape.cx" [attr.cy]="shape.cy" [attr.r]="shape.r" [attr.opacity]="shape.pale ? paleOpacity : null" />
      }
    }
  </svg>`,
  styles: `
    :host {
      display: inline-flex;
      flex: none;
      color: var(--iconStandartColor);
    }
  `,
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountIconComponent {
  readonly iconKey = input<string | null | undefined>(null);
  readonly kind = input.required<SourceKind>();
  readonly size = input(DEFAULT_SIZE);

  protected readonly paleOpacity = PALE_OPACITY;
  protected readonly key = computed(() => shownAccountIconKey(this.iconKey(), this.kind()));
  protected readonly shapes = computed(() => ACCOUNT_ICON_SHAPES[this.key()]);
}
