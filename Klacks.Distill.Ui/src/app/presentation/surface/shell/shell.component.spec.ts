// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { LanguageService } from '../../../application/preferences/language.service';
import { UiLanguage } from '../../../domain/models/preferences/ui-language.type';
import { settingsOf } from '../../../testing/ai-settings.testing';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { ToastService } from '../../toast/toast.service';
import { ShellComponent } from './shell.component';

describe('ShellComponent', () => {
  const SETTINGS_URL = '/api/settings';
  const WELCOME_URL = '/api/assistant/welcome';
  const NOTE_LANGUAGE_ERROR_START = 'The interface language is changed, but the language for new notes could not be saved.';
  let shown: ComponentFixture<ShellComponent> | undefined;

  const configure = (): void => {
    TestBed.configureTestingModule({
      imports: [ShellComponent],
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
  };

  const open = (stored: string | null = 'en'): HTMLElement => {
    shown?.destroy();
    const fixture = TestBed.createComponent(ShellComponent);
    shown = fixture;
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/assistant/history').flush([]);
    http.match({ method: 'POST', url: WELCOME_URL }).forEach((request) => request.flush(null, { status: 204, statusText: 'No Content' }));
    http.expectOne('/api/owner-notifications/open').flush({ groups: [], channelState: 'NotConfigured', telegramConfigured: false, securityAlertsReady: false, quietNow: false, nextAllowedUtc: null });
    if (stored !== null) http.expectOne({ method: 'GET', url: SETTINGS_URL }).flush(settingsOf({ noteLanguage: stored, dailyTokenBudget: 7 }));
    return fixture.nativeElement as HTMLElement;
  };

  const create = (): HTMLElement => {
    configure();
    return open();
  };

  beforeEach(() => globalThis.localStorage.clear());

  afterEach(() => {
    shown = undefined;
    TestBed.resetTestingModule();
    globalThis.localStorage.clear();
  });

  it('renders header, navigation, the page outlet and footer', () => {
    const host = create();

    expect(host.querySelector('app-header')).not.toBeNull();
    expect(host.querySelector('app-nav')).not.toBeNull();
    expect(host.querySelector('main#main-content router-outlet')).not.toBeNull();
    expect(host.querySelector('app-footer')).not.toBeNull();
  });

  it('starts reading the open notifications once, for the bell in the header', () => {
    const host = create();

    expect(host.querySelector('app-header app-notification-bell #header-notifications')).not.toBeNull();
  });

  it('stops reading the open notifications when the frame ends, and reads again for the next sign-in', () => {
    const host = create();
    expect(host).not.toBeNull();
    TestBed.resetTestingModule();
    configure();

    const again = open(null);

    expect(again.querySelector('#header-notifications')).not.toBeNull();
  });

  it('carries the assistant bar outside the page outlet, so it stays on every page', () => {
    const host = create();

    expect(host.querySelector('app-assistant-bar')).not.toBeNull();
    expect(host.querySelector('main#main-content app-assistant-bar')).toBeNull();
  });

  it('asks for the start greeting once per page view: not again for a new frame in the same view (a new sign-in), but again after a reload', () => {
    configure();
    const http = TestBed.inject(HttpTestingController);
    const first = TestBed.createComponent(ShellComponent);
    first.detectChanges();
    expect(http.match({ method: 'POST', url: WELCOME_URL })).toHaveLength(1);
    first.destroy();

    const second = TestBed.createComponent(ShellComponent);
    second.detectChanges();
    expect(http.match({ method: 'POST', url: WELCOME_URL })).toHaveLength(0);
    second.destroy();

    TestBed.resetTestingModule();
    configure();
    TestBed.createComponent(ShellComponent).detectChanges();
    expect(TestBed.inject(HttpTestingController).match({ method: 'POST', url: WELCOME_URL })).toHaveLength(1);
  });

  it('puts the profile and below it the settings into the bottom group of the rail, like the sister product', () => {
    const host = create();

    const bottom = Array.from(host.querySelectorAll('app-nav .nav-bottom a'));
    expect(bottom.map((link) => link.getAttribute('href'))).toEqual(['/profile', '/settings']);
    expect(bottom[0].getAttribute('aria-label')).toBe('My Profile');
    expect(host.querySelector('app-nav .nav-main a[href="/profile"]')).toBeNull();
    expect(host.querySelector('app-nav .nav-main a[href="/settings"]')).toBeNull();
  });

  describe('note language at the first load', () => {
    const noteLanguageTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl as string);

    it('makes the note language follow the UI language when they differ, with the stored budget', () => {
      configure();
      TestBed.inject(LanguageService).language.set('fr' satisfies UiLanguage);

      open('de');

      const put = TestBed.inject(HttpTestingController).expectOne({ method: 'PUT', url: SETTINGS_URL });
      expect(put.request.body).toEqual({ noteLanguage: 'fr', dailyTokenBudget: 7 });
      put.flush(null, { status: 204, statusText: 'No Content' });
      expect(noteLanguageTexts()).toEqual([]);
    });

    it('sends nothing when the stored language already is the UI language', () => {
      configure();

      open('en-GB');

      TestBed.inject(HttpTestingController).expectNone({ method: 'PUT', url: SETTINGS_URL });
    });

    it('asks only once per browser: a second frame, even after a new page load, reads and writes nothing', () => {
      configure();
      TestBed.inject(LanguageService).language.set('it' satisfies UiLanguage);
      open('de');
      TestBed.inject(HttpTestingController).expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, { status: 204, statusText: 'No Content' });

      open(null);

      const http = TestBed.inject(HttpTestingController);
      http.expectNone({ method: 'GET', url: SETTINGS_URL });
      http.expectNone({ method: 'PUT', url: SETTINGS_URL });

      TestBed.resetTestingModule();
      configure();
      TestBed.inject(LanguageService).language.set('fr' satisfies UiLanguage);
      open(null);

      TestBed.inject(HttpTestingController).expectNone({ method: 'GET', url: SETTINGS_URL });
    });

    it('shows an error toast when the note language cannot be saved, and tries again at the next frame', () => {
      configure();
      TestBed.inject(LanguageService).language.set('fr' satisfies UiLanguage);
      open('de');
      TestBed.inject(HttpTestingController).expectOne({ method: 'PUT', url: SETTINGS_URL }).flush(null, { status: 500, statusText: 'Error' });

      expect(noteLanguageTexts().map((text) => text.slice(0, NOTE_LANGUAGE_ERROR_START.length))).toEqual([NOTE_LANGUAGE_ERROR_START]);

      open('de');
      TestBed.inject(HttpTestingController).expectOne({ method: 'PUT', url: SETTINGS_URL });
    });
  });
});
