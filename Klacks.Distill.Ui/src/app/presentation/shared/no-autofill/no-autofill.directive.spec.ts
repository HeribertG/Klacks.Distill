// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { NoAutofillDirective } from './no-autofill.directive';

@Component({
  imports: [NoAutofillDirective],
  template: `<input id="marked" type="password" appNoAutofill /><input id="plain" type="password" autocomplete="current-password" />`,
})
class HostComponent {}

describe('NoAutofillDirective', () => {
  const marked = (): HTMLInputElement => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    return (fixture.nativeElement as HTMLElement).querySelector('#marked') as HTMLInputElement;
  };

  it('asks for a new password instead of a stored one and sets the opt-outs of the common password managers', () => {
    const input = marked();

    expect(input.getAttribute('autocomplete')).toBe('new-password');
    expect(input.getAttribute('data-1p-ignore')).toBe('');
    expect(input.getAttribute('data-lpignore')).toBe('true');
    expect(input.getAttribute('data-bwignore')).toBe('');
    expect(input.getAttribute('data-form-type')).toBe('other');
  });

  it('leaves an input without the directive alone', () => {
    const fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
    const plain = (fixture.nativeElement as HTMLElement).querySelector('#plain') as HTMLInputElement;

    expect(plain.getAttribute('autocomplete')).toBe('current-password');
    expect(plain.hasAttribute('data-1p-ignore')).toBe(false);
  });
});
