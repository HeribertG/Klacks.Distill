// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { StatusDot } from '../../../application/shared/status-dot.type';
import { StatusDotComponent } from './status-dot.component';

describe('StatusDotComponent', () => {
  let fixture: ComponentFixture<StatusDotComponent>;

  const render = (dot: StatusDot, label = 'OK'): HTMLElement => {
    fixture = TestBed.createComponent(StatusDotComponent);
    fixture.componentRef.setInput('dot', dot);
    fixture.componentRef.setInput('label', label);
    fixture.detectChanges();
    return fixture.nativeElement.querySelector('.status-dot') as HTMLElement;
  };

  it.each([
    ['ok', 'check'],
    ['warning', 'exclamation'],
    ['danger', 'exclamation'],
    ['off', 'minus'],
  ] as const)('draws the status %s with the mark %s and the matching colour class', (dot, icon) => {
    const element = render(dot);

    expect(element.classList.contains(`dot-${dot}`)).toBe(true);
    expect(element.querySelector('svg')?.getAttribute('data-icon')).toBe(icon);
  });

  it('names the state in words as tooltip and accessible name, so colour is never the only carrier', () => {
    const element = render('danger', 'New sign-in needed');

    expect(element.getAttribute('role')).toBe('img');
    expect(element.getAttribute('title')).toBe('New sign-in needed');
    expect(element.getAttribute('aria-label')).toBe('New sign-in needed');
  });

  it('can be decorative when the state stands in visible words next to it: hidden from screen readers, tooltip kept', () => {
    fixture = TestBed.createComponent(StatusDotComponent);
    fixture.componentRef.setInput('dot', 'ok');
    fixture.componentRef.setInput('label', 'OK');
    fixture.componentRef.setInput('decorative', true);
    fixture.detectChanges();

    const element = fixture.nativeElement.querySelector('.status-dot') as HTMLElement;
    expect(element.getAttribute('aria-hidden')).toBe('true');
    expect(element.getAttribute('role')).toBeNull();
    expect(element.getAttribute('aria-label')).toBeNull();
    expect(element.getAttribute('title')).toBe('OK');
  });

  it('follows a changed status', () => {
    render('ok');

    fixture.componentRef.setInput('dot', 'off');
    fixture.detectChanges();

    const element = fixture.nativeElement.querySelector('.status-dot') as HTMLElement;
    expect(element.classList.contains('dot-off')).toBe(true);
    expect(element.classList.contains('dot-ok')).toBe(false);
  });
});
