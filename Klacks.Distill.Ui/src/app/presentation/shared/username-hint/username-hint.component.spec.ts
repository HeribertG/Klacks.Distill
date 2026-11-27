// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentRef } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { OWNER_USERNAME } from '../../../domain/constants/owner-username.constants';
import { UsernameHintComponent } from './username-hint.component';

describe('UsernameHintComponent', () => {
  let fixture: ComponentFixture<UsernameHintComponent>;

  beforeEach(async () => {
    TestBed.configureTestingModule({ imports: [UsernameHintComponent] });
    fixture = TestBed.createComponent(UsernameHintComponent);
    fixture.detectChanges();
    await fixture.whenStable();
  });

  it('renders one read-only text field the password manager can use as user name, out of reach for keyboard and screen reader', () => {
    const field = (fixture.nativeElement as HTMLElement).querySelector('input') as HTMLInputElement;

    expect(field.type).toBe('text');
    expect(field.readOnly).toBe(true);
    expect(field.getAttribute('autocomplete')).toBe('username');
    expect(field.getAttribute('tabindex')).toBe('-1');
    expect(field.getAttribute('aria-hidden')).toBe('true');
    expect(field.getAttribute('name')).toBe('username');
    expect(field.value).toBe(OWNER_USERNAME);
    expect(field.classList.contains('visually-hidden')).toBe(true);
  });

  it('shows another identity when one is given, so that a secret field of another purpose never carries the owner name', async () => {
    (fixture.componentRef as ComponentRef<UsernameHintComponent>).setInput('username', 'api-key:deepseek');
    fixture.detectChanges();
    await fixture.whenStable();

    const field = (fixture.nativeElement as HTMLElement).querySelector('input') as HTMLInputElement;
    expect(field.value).toBe('api-key:deepseek');
    expect(field.readOnly).toBe(true);
    expect(field.getAttribute('autocomplete')).toBe('username');
    expect(field.value).not.toBe(OWNER_USERNAME);
  });
});
