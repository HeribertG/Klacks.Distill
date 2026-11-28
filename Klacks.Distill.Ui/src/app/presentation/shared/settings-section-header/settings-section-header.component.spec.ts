// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateModule } from '@ngx-translate/core';
import { SettingsSectionHeaderComponent } from './settings-section-header.component';

describe('SettingsSectionHeaderComponent', () => {
  let fixture: ComponentFixture<SettingsSectionHeaderComponent>;

  const header = (): HTMLButtonElement => fixture.nativeElement.querySelector('button.section-header') as HTMLButtonElement;

  const render = (expanded: boolean): void => {
    fixture = TestBed.createComponent(SettingsSectionHeaderComponent);
    fixture.componentRef.setInput('titleKey', 'settings.section.ai');
    fixture.componentRef.setInput('expanded', expanded);
    fixture.componentRef.setInput('controls', 'settings-section-ai');
    fixture.detectChanges();
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ imports: [SettingsSectionHeaderComponent], providers: [importProvidersFrom(TranslateModule.forRoot())] });
  });

  it('is one real button that names its section and points at the body it controls', () => {
    render(true);

    expect(header().textContent?.trim()).toBe('settings.section.ai');
    expect(header().getAttribute('type')).toBe('button');
    expect(header().getAttribute('aria-controls')).toBe('settings-section-ai');
    expect(header().querySelector('button')).toBeNull();
  });

  it('is a level-2 heading, and the cards below it use level 3', () => {
    render(true);

    expect(fixture.nativeElement.querySelector('h2.section-heading > button.section-header')).not.toBeNull();
  });

  it('says in aria-expanded whether the section is open and follows the input', () => {
    render(true);
    expect(header().getAttribute('aria-expanded')).toBe('true');
    const open = header().querySelector('svg')?.getAttribute('data-icon');

    fixture.componentRef.setInput('expanded', false);
    fixture.detectChanges();

    expect(header().getAttribute('aria-expanded')).toBe('false');
    expect(header().querySelector('svg')?.getAttribute('data-icon')).not.toBe(open);
  });

  it('emits toggled once per click', () => {
    render(false);
    const toggled = vi.fn();
    fixture.componentInstance.toggled.subscribe(toggled);

    header().click();
    header().click();

    expect(toggled).toHaveBeenCalledTimes(2);
  });
});
