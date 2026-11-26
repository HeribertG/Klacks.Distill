// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { DistillTranslateLoader } from '../../../infrastructure/i18n/distill-translate-loader';
import { PasswordInputComponent } from './password-input.component';

describe('PasswordInputComponent', () => {
  const create = () => {
    TestBed.configureTestingModule({
      imports: [PasswordInputComponent],
      providers: [
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: DistillTranslateLoader } })),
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
