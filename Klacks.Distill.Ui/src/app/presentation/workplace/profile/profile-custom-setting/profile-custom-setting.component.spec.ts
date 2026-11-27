// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LanguageService } from '../../../../application/preferences/language.service';
import { ThemeService } from '../../../../application/preferences/theme.service';
import { PreferenceStorageService } from '../../../../infrastructure/storage/preference-storage.service';
import { textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ProfileCustomSettingComponent } from './profile-custom-setting.component';

const THEME_SELECT = 'profile-custom-setting-theme-select';
const LANGUAGE_SELECT = 'profile-custom-setting-language-select';

describe('ProfileCustomSettingComponent', () => {
  const create = () => {
    const storage = { read: vi.fn().mockReturnValue(null), write: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ProfileCustomSettingComponent],
      providers: [englishTranslation(), { provide: PreferenceStorageService, useValue: storage }],
    });
    useEnglish();
    const fixture = TestBed.createComponent(ProfileCustomSettingComponent);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement, storage };
  };

  const options = (host: HTMLElement, selectId: string): HTMLOptionElement[] =>
    Array.from(host.querySelectorAll<HTMLOptionElement>(`#${selectId} option`));

  const choose = (fixture: ComponentFixture<ProfileCustomSettingComponent>, selectId: string, value: string): void => {
    const select = (fixture.nativeElement as HTMLElement).querySelector(`#${selectId}`) as HTMLSelectElement;
    select.value = value;
    select.dispatchEvent(new Event('change'));
    fixture.detectChanges();
  };

  afterEach(() => {
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('data-theme');
    document.documentElement.removeAttribute('lang');
    TestBed.resetTestingModule();
  });

  it('shows the tile header and labels both selects', () => {
    const { host } = create();

    expect(textOf(host.querySelector('#profile-custom-setting-header'))).toBe('Personal settings');
    expect(textOf(host.querySelector(`label[for="${THEME_SELECT}"]`))).toBe('Theme');
    expect(textOf(host.querySelector(`label[for="${LANGUAGE_SELECT}"]`))).toBe('Selected language:');
  });

  it('offers the eight themes in the order of the sister product, with translated names, and selects the current one', () => {
    const { host } = create();
    const themes = options(host, THEME_SELECT);

    expect(themes.map((option) => option.value)).toEqual(['light', 'klacks', 'dark', 'high-contrast', 'blue', 'warm', 'oled', 'dimmed']);
    expect(themes.map((option) => textOf(option))).toEqual(['Light', 'Klacks', 'Dark', 'High Contrast', 'Blue', 'Warm', 'OLED Dark', 'Dimmed']);
    expect(themes.filter((option) => option.selected).map((option) => option.value)).toEqual([TestBed.inject(ThemeService).theme()]);
  });

  it('applies and stores the chosen theme at once', () => {
    const { fixture, storage } = create();

    choose(fixture, THEME_SELECT, 'klacks');

    expect(TestBed.inject(ThemeService).theme()).toBe('klacks');
    expect(document.documentElement.getAttribute('data-theme')).toBe('klacks');
    expect(storage.write).toHaveBeenCalledWith('distill.theme', 'klacks');
  });

  it('ignores a value that is not one of the themes', () => {
    const { fixture, storage } = create();
    const before = TestBed.inject(ThemeService).theme();

    choose(fixture, THEME_SELECT, 'sepia');

    expect(TestBed.inject(ThemeService).theme()).toBe(before);
    expect(storage.write).not.toHaveBeenCalled();
  });

  it('names every language in its own language and selects the current one', () => {
    const { host } = create();
    const languages = options(host, LANGUAGE_SELECT);

    expect(languages.map((option) => option.value)).toEqual(['de', 'en', 'fr', 'it']);
    expect(languages.map((option) => textOf(option))).toEqual(['Deutsch', 'English', 'Français', 'Italiano']);
    expect(languages.filter((option) => option.selected).map((option) => option.value)).toEqual([TestBed.inject(LanguageService).language()]);
  });

  it('switches and stores the chosen language, and the tile follows it', () => {
    const { fixture, host, storage } = create();

    choose(fixture, LANGUAGE_SELECT, 'de');

    expect(TestBed.inject(LanguageService).language()).toBe('de');
    expect(document.documentElement.lang).toBe('de');
    expect(storage.write).toHaveBeenCalledWith('distill.language', 'de');
    expect(textOf(host.querySelector('#profile-custom-setting-header'))).toBe('Persönliche Einstellungen');
  });
});
