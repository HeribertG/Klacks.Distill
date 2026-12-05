// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LanguageService } from '../../../../application/preferences/language.service';
import { ThemeService } from '../../../../application/preferences/theme.service';
import { PreferenceStorageService } from '../../../../infrastructure/storage/preference-storage.service';
import { settingsOf } from '../../../../testing/ai-settings.testing';
import { textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { ToastService } from '../../../toast/toast.service';
import { ProfileCustomSettingComponent } from './profile-custom-setting.component';

const THEME_SELECT = 'profile-custom-setting-theme-select';
const LANGUAGE_SELECT = 'profile-custom-setting-language-select';
const NOTIFICATION_LANGUAGE_URL = '/api/owner-notifications/language';

describe('ProfileCustomSettingComponent', () => {
  const create = () => {
    const storage = { read: vi.fn().mockReturnValue(null), write: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ProfileCustomSettingComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation(), { provide: PreferenceStorageService, useValue: storage }],
    });
    useEnglish();
    const fixture = TestBed.createComponent(ProfileCustomSettingComponent);
    fixture.detectChanges();
    return { fixture, host: fixture.nativeElement as HTMLElement, storage, http: TestBed.inject(HttpTestingController) };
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
    TestBed.inject(HttpTestingController).match(NOTIFICATION_LANGUAGE_URL);
    TestBed.inject(HttpTestingController).verify();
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
    const { fixture, host, storage, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'de');
    http.expectOne('/api/settings').flush(settingsOf({ noteLanguage: 'de' }));

    expect(TestBed.inject(LanguageService).language()).toBe('de');
    expect(document.documentElement.lang).toBe('de');
    expect(storage.write).toHaveBeenCalledWith('distill.language', 'de');
    expect(textOf(host.querySelector('#profile-custom-setting-header'))).toBe('Persönliche Einstellungen');
  });

  it('says under the language that Distill writes new notes in it', () => {
    const { host } = create();

    expect(textOf(host.querySelector('#profile-custom-setting-language-hint'))).toBe(
      'Distill writes new notes in this language, whatever the language of the mail or Slack message.',
    );
    expect(host.querySelector(`#${LANGUAGE_SELECT}`)?.getAttribute('aria-describedby')).toBe('profile-custom-setting-language-hint');
  });

  it('sets the note language on the server to the chosen language and leaves the budget alone', () => {
    const { fixture, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'fr');
    http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ noteLanguage: 'de', dailyTokenBudget: 777 }));
    const put = http.expectOne({ method: 'PUT', url: '/api/settings' });

    expect(put.request.body).toEqual({ noteLanguage: 'fr', dailyTokenBudget: 777 });
    put.flush(null, { status: 204, statusText: 'No Content' });
    expect(TestBed.inject(ToastService).toasts()).toEqual([]);
  });

  it('sends nothing when the stored note language already is the chosen language', () => {
    const { fixture, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'en');
    http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ noteLanguage: 'en-GB' }));

    http.expectNone({ method: 'PUT', url: '/api/settings' });
  });

  it('sends nothing for a value that is not one of the languages', () => {
    const { fixture, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'es');

    http.expectNone('/api/settings');
  });

  it('keeps the language of the interface and shows an error toast, in the new language, when the note language cannot be saved', () => {
    const { fixture, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'de');
    http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ noteLanguage: 'en' }));
    http.expectOne({ method: 'PUT', url: '/api/settings' }).flush(null, { status: 500, statusText: 'Server Error' });

    expect(TestBed.inject(LanguageService).language()).toBe('de');
    expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual([
      'Die Oberfläche ist umgestellt, aber die Sprache für neue Notizen konnte nicht gespeichert werden. Wähle die Sprache später noch einmal.',
    ]);
  });

  it('says nothing when the session has ended (the sign-in page takes over)', () => {
    const { fixture, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'de');
    http.expectOne({ method: 'GET', url: '/api/settings' }).flush(null, { status: 401, statusText: 'Unauthorized' });

    expect(TestBed.inject(ToastService).toasts()).toEqual([]);
  });

  it('writes quick changes one after the other, so the last choice is the one that stays', () => {
    const { fixture, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'fr');
    choose(fixture, LANGUAGE_SELECT, 'it');
    http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ noteLanguage: 'de' }));
    const first = http.expectOne({ method: 'PUT', url: '/api/settings' });
    expect(first.request.body.noteLanguage).toBe('fr');
    http.expectNone({ method: 'GET', url: '/api/settings' });

    first.flush(null, { status: 204, statusText: 'No Content' });
    http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ noteLanguage: 'fr' }));
    const second = http.expectOne({ method: 'PUT', url: '/api/settings' });

    expect(second.request.body.noteLanguage).toBe('it');
    second.flush(null, { status: 204, statusText: 'No Content' });
  });

  it('makes the language of the notifications follow, one change after the other', () => {
    const { fixture, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'fr');
    choose(fixture, LANGUAGE_SELECT, 'it');
    const first = http.expectOne({ method: 'PUT', url: NOTIFICATION_LANGUAGE_URL });
    expect(first.request.body).toEqual({ language: 'fr' });
    first.flush(null, { status: 204, statusText: 'No Content' });
    const second = http.expectOne({ method: 'PUT', url: NOTIFICATION_LANGUAGE_URL });

    expect(second.request.body).toEqual({ language: 'it' });
    second.flush(null, { status: 204, statusText: 'No Content' });
    http.match('/api/settings');
  });

  it('says nothing when the language of the notifications cannot be saved', () => {
    const { fixture, http } = create();

    choose(fixture, LANGUAGE_SELECT, 'fr');
    http.expectOne({ method: 'PUT', url: NOTIFICATION_LANGUAGE_URL }).flush(null, { status: 500, statusText: 'Server Error' });
    http.expectOne({ method: 'GET', url: '/api/settings' }).flush(settingsOf({ noteLanguage: 'fr' }));

    expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    expect(TestBed.inject(LanguageService).language()).toBe('fr');
  });
});
