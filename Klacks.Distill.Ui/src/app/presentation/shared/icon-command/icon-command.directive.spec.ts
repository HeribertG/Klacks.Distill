// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { Component, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { faTrash } from '@fortawesome/free-solid-svg-icons';
import { IconCommandTone } from './icon-command-tone.type';
import { IconCommandDirective } from './icon-command.directive';

@Component({
  imports: [IconCommandDirective, FaIconComponent],
  template: `<button
    type="button"
    appIconCommand
    class="probe"
    [label]="label()"
    [tone]="tone()"
    [disabled]="disabled()"
    (click)="clicks.set(clicks() + 1)"
  >
    <fa-icon [icon]="icon" aria-hidden="true" />
  </button>`,
})
class HostComponent {
  readonly icon = faTrash;
  readonly label = signal('Remove "Privat"');
  readonly tone = signal<IconCommandTone>('default');
  readonly disabled = signal(false);
  readonly clicks = signal(0);
}

describe('IconCommandDirective', () => {
  let fixture: ComponentFixture<HostComponent>;
  const button = (): HTMLButtonElement => fixture.nativeElement.querySelector('button.probe') as HTMLButtonElement;

  beforeEach(() => {
    fixture = TestBed.createComponent(HostComponent);
    fixture.detectChanges();
  });

  it('gives the button the class of the icon command and makes the label its tooltip and accessible name, with no text', () => {
    expect(button().classList.contains('icon-command')).toBe(true);
    expect(button().getAttribute('title')).toBe('Remove "Privat"');
    expect(button().getAttribute('aria-label')).toBe('Remove "Privat"');
    expect(button().querySelector('svg')).not.toBeNull();
    expect(button().textContent?.trim()).toBe('');
  });

  it('follows a changed label and keeps the click of the button it sits on', () => {
    fixture.componentInstance.label.set('Remove "Arbeit"');
    fixture.detectChanges();
    button().click();

    expect(button().getAttribute('aria-label')).toBe('Remove "Arbeit"');
    expect(fixture.componentInstance.clicks()).toBe(1);
  });

  it('does not click while disabled', () => {
    fixture.componentInstance.disabled.set(true);
    fixture.detectChanges();
    button().click();

    expect(button().disabled).toBe(true);
    expect(fixture.componentInstance.clicks()).toBe(0);
  });

  it('marks the tone with a class and drops it when the tone changes', () => {
    fixture.componentInstance.tone.set('attention');
    fixture.detectChanges();
    expect(button().classList.contains('tone-attention')).toBe(true);

    fixture.componentInstance.tone.set('danger');
    fixture.detectChanges();
    expect(button().classList.contains('tone-attention')).toBe(false);
    expect(button().classList.contains('tone-danger')).toBe(true);
  });
});
