// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One input for a second-factor code: an authenticator code (numeric keyboard, the browser may offer a received one-time code) or a
 * recovery code (letters, no automatic capitals). Spell checking is always off, and no password manager is asked to store it.
 * @param value - Two-way bound input value
 * @param inputId - HTML id attribute for the input element
 * @param kind - totp for the 6-digit authenticator code, recovery for a recovery code
 * @param describedBy - Optional ids of the elements that describe the input (hints, inline errors)
 * @param invalid - Marks the input as invalid for assistive technology
 * @param focusOnOpen - Puts the keyboard focus into the input once it is shown (also the autofocus target of a dialog)
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, ElementRef, input, model, viewChild } from '@angular/core';
import { RECOVERY_CODE_INPUT_MAX_LENGTH, TOTP_INPUT_MAX_LENGTH } from '../../../domain/constants/second-factor.constants';
import { CodeInputKind } from './code-input-kind.type';

const NUMERIC = 'numeric';
const ONE_TIME_CODE = 'one-time-code';
const OFF = 'off';
const TOTP: CodeInputKind = 'totp';

@Component({
  selector: 'app-code-input',
  templateUrl: './code-input.component.html',
  styleUrl: './code-input.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CodeInputComponent {
  readonly value = model<string>('');
  readonly inputId = input.required<string>();
  readonly kind = input<CodeInputKind>(TOTP);
  readonly describedBy = input<string | null>(null);
  readonly invalid = input<boolean>(false);
  readonly focusOnOpen = input<boolean>(false);

  protected readonly inputMode = computed(() => (this.kind() === TOTP ? NUMERIC : null));
  protected readonly autocomplete = computed(() => (this.kind() === TOTP ? ONE_TIME_CODE : OFF));
  protected readonly maxLength = computed(() => (this.kind() === TOTP ? TOTP_INPUT_MAX_LENGTH : RECOVERY_CODE_INPUT_MAX_LENGTH));

  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');

  constructor() {
    afterNextRender(() => {
      if (this.focusOnOpen()) this.focus();
    });
  }

  focus(): void {
    this.field().nativeElement.focus();
  }
}