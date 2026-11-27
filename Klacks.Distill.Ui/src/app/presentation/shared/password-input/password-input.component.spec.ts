// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { PasswordInputComponent } from './password-input.component';

describe('PasswordInputComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({
      imports: [PasswordInputComponent],
      providers: [
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
    const fixture = TestBed.createComponent(PasswordInputComponent);
    fixture.detectChanges();
    const host = fixture.nativeElement as HTMLElement;
    return {
      fixture,
      input: host.querySelector('input') as HTMLInputElement,
      toggle: host.querySelector('button') as HTMLButtonElement,
    };
  };

  it('starts hidden with the translated show label', () => {
    const { input, toggle } = create();

    expect(input.type).toBe('password');
    expect(toggle.getAttribute('aria-label')).toBe('Show password');
    expect(toggle.getAttribute('aria-pressed')).toBe('false');
  });

  it('shows the text and the translated hide label after the toggle button is clicked, and hides it again', () => {
    const { fixture, input, toggle } = create();

    toggle.click();
    fixture.detectChanges();
    expect(input.type).toBe('text');
    expect(toggle.getAttribute('aria-label')).toBe('Hide password');

    toggle.click();
    fixture.detectChanges();
    expect(input.type).toBe('password');
  });

  it('names the toggle by the labels the field gives, for a secret that is not a password', () => {
    const { fixture, toggle } = create();
    fixture.componentRef.setInput('showLabelKey', 'ai-settings.provider.key-show');
    fixture.componentRef.setInput('hideLabelKey', 'ai-settings.provider.key-hide');
    fixture.detectChanges();

    expect(toggle.getAttribute('aria-label')).toBe('Show key');
    toggle.click();
    fixture.detectChanges();
    expect(toggle.getAttribute('aria-label')).toBe('Hide key');
  });

  it('keeps spell checking and automatic capitals off, also while the text is shown', () => {
    const { fixture, input, toggle } = create();

    expect(input.getAttribute('spellcheck')).toBe('false');
    expect(input.getAttribute('autocapitalize')).toBe('off');
    toggle.click();
    fixture.detectChanges();
    expect(input.getAttribute('spellcheck')).toBe('false');
    expect(input.getAttribute('autocapitalize')).toBe('off');
  });

  it('carries no opt-out attribute of password managers by default, so the sign-in forms stay saveable', () => {
    const { input } = create();

    for (const name of ['data-1p-ignore', 'data-lpignore', 'data-bwignore', 'data-form-type']) {
      expect(input.hasAttribute(name), name).toBe(false);
    }
  });

  it('puts the opt-out attributes of the common password managers on the input itself when asked to', () => {
    const { fixture, input } = create();

    fixture.componentRef.setInput('passwordManagerOptOut', true);
    fixture.detectChanges();

    expect(input.getAttribute('data-1p-ignore')).toBe('');
    expect(input.getAttribute('data-lpignore')).toBe('true');
    expect(input.getAttribute('data-bwignore')).toBe('');
    expect(input.getAttribute('data-form-type')).toBe('other');
    expect(input.getAttribute('autocomplete')).toBe('current-password');
  });

  it('removes the opt-out attributes again when it is switched off', () => {
    const { fixture, input } = create();
    fixture.componentRef.setInput('passwordManagerOptOut', true);
    fixture.detectChanges();

    fixture.componentRef.setInput('passwordManagerOptOut', false);
    fixture.detectChanges();

    expect(input.hasAttribute('data-1p-ignore')).toBe(false);
    expect(input.hasAttribute('data-form-type')).toBe(false);
  });

  it('passes name and maximum length to the input and leaves the length off when null', () => {
    const { fixture, input } = create();
    expect(input.getAttribute('maxlength')).toBeNull();

    fixture.componentRef.setInput('maxLength', 128);
    fixture.componentRef.setInput('name', 'newPassword');
    fixture.detectChanges();

    expect(input.getAttribute('maxlength')).toBe('128');
    expect(input.getAttribute('name')).toBe('newPassword');
  });

  it('marks the input for the dialog autofocus only when asked', () => {
    const { fixture, input } = create();
    expect(input.hasAttribute('ngbautofocus')).toBe(false);

    fixture.componentRef.setInput('focusOnOpen', true);
    fixture.detectChanges();

    expect(input.hasAttribute('ngbautofocus')).toBe(true);
  });

  it('moves the keyboard focus into the input on focus()', () => {
    const { fixture, input } = create();
    document.body.appendChild(fixture.nativeElement as HTMLElement);

    fixture.componentInstance.focus();

    expect(document.activeElement).toBe(input);
    (fixture.nativeElement as HTMLElement).remove();
  });
});
