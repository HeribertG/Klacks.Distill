// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reusable password input with a show/hide toggle button. Spell checking and automatic capitals are always off, so a
 * shown secret is never handed to a spell checker.
 * @param value - Two-way bound input value
 * @param inputId - HTML id attribute for the input element
 * @param name - HTML name attribute for the input element
 * @param placeholder - Optional placeholder text
 * @param autocomplete - HTML autocomplete attribute (default: 'current-password')
 * @param inputClass - Additional CSS class for the input element
 * @param describedBy - Optional ids of the elements that describe the input (rules, inline errors)
 * @param invalid - Marks the input as invalid for assistive technology
 * @param required - Marks the input as required for assistive technology
 * @param maxLength - Optional maximum number of characters, none when null
 * @param focusOnOpen - Puts the keyboard focus into the input once it is shown (also the autofocus target of a dialog)
 * @param disabled - Freezes the input, for example while a request with its value runs; conceal() hides a shown text again
 * @param passwordManagerOptOut - Puts the opt-out attributes of the common password managers on the input (1Password, LastPass,
 * Bitwarden, generic form type): for a secret that is not the sign-in password, so no manager offers to store or fill it
 * @param showLabelKey - i18n key of the toggle's name while the text is hidden (default: show password)
 * @param hideLabelKey - i18n key of the toggle's name while the text is shown (default: hide password)
 */
import { afterNextRender, ChangeDetectionStrategy, Component, ElementRef, input, model, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { FontAwesomeModule } from '@fortawesome/angular-fontawesome';
import { faEye, faEyeSlash } from '@fortawesome/free-solid-svg-icons';
import { TranslateModule } from '@ngx-translate/core';

@Component({
  selector: 'app-password-input',
  templateUrl: './password-input.component.html',
  styleUrls: ['./password-input.component.scss'],
  imports: [FormsModule, FontAwesomeModule, TranslateModule],
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PasswordInputComponent {
  readonly value = model<string>('');
  readonly inputId = input<string>('password-input');
  readonly name = input<string>('password');
  readonly placeholder = input<string>('');
  readonly autocomplete = input<string>('current-password');
  readonly inputClass = input<string>('');
  readonly describedBy = input<string | null>(null);
  readonly invalid = input<boolean>(false);
  readonly required = input<boolean>(false);
  readonly maxLength = input<number | null>(null);
  readonly focusOnOpen = input<boolean>(false);
  readonly disabled = input<boolean>(false);
  readonly passwordManagerOptOut = input<boolean>(false);
  readonly showLabelKey = input<string>('password-input.show');
  readonly hideLabelKey = input<string>('password-input.hide');

  readonly showPassword = signal(false);

  readonly faEye = faEye;
  readonly faEyeSlash = faEyeSlash;

  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');

  constructor() {
    afterNextRender(() => {
      if (this.focusOnOpen()) this.focus();
    });
  }

  focus(): void {
    this.field().nativeElement.focus();
  }

  toggleVisibility(): void {
    this.showPassword.update((visible) => !visible);
  }

  conceal(): void {
    this.showPassword.set(false);
  }
}
