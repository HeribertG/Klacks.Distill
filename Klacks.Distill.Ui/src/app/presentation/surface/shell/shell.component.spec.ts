// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, DeferBlockBehavior, DeferBlockState, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { LanguageService } from '../../../application/preferences/language.service';
import { UiLanguage } from '../../../domain/models/preferences/ui-language.type';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { ToastService } from '../../toast/toast.service';
import { ShellComponent } from './shell.component';

const NO_BRIEFING = { offered: false, sinceUtc: '2026-12-11T08:00:00Z', untilUtc: '2026-12-11T13:00:00Z', newCount: 0, points: [], pauseHours: 3 };

describe('ShellComponent', () => {
  const SETTINGS_URL = '/api/settings';
  const FOLLOW_URL = '/api/settings/note-language/ui-language';
  const WELCOME_URL = '/api/assistant/welcome';
  const NOTE_LANGUAGE_ERROR_START = 'The interface language is changed, but the language for new notes could not be saved.';
  let shown: ComponentFixture<ShellComponent> | undefined;

  const configure = (): void => {
    TestBed.configureTestingModule({
      imports: [ShellComponent],
      deferBlockBehavior: DeferBlockBehavior.Manual,
      providers: [
        provideRouter([]),
        provideHttpClient(),
        provideHttpClientTesting(),
        importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } })),
      ],
    });
    TestBed.inject(TranslateService).use('en');
  };

  const render = async (fixture: ComponentFixture<ShellComponent>): Promise<void> => {
    fixture.detectChanges();
    for (const block of await fixture.getDeferBlocks()) await block.render(DeferBlockState.Complete);
  };

  const open = async (answerNoteLanguage = true, briefing: object = NO_BRIEFING): Promise<HTMLElement> => {
    shown?.destroy();
    const fixture = TestBed.createComponent(ShellComponent);
    shown = fixture;
    await render(fixture);
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/assistant/history').flush([]);
    http.match({ method: 'POST', url: WELCOME_URL }).forEach((request) => request.flush(null, { status: 204, statusText: 'No Content' }));
    http.expectOne('/api/owner-notifications/open').flush({ groups: [], channelState: 'NotConfigured', telegramConfigured: false, securityAlertsReady: false, quietNow: false, nextAllowedUtc: null });
    http.match('/api/briefing').forEach((request) => request.flush(briefing));
    if (answerNoteLanguage) http.expectOne({ method: 'PUT', url: FOLLOW_URL }).flush(null, { status: 204, statusText: 'No Content' });
    return fixture.nativeElement as HTMLElement;
  };

  const create = async (): Promise<HTMLElement> => {
    configure();
    return open();
  };

  beforeEach(() => globalThis.localStorage.clear());

  it('shows the briefing line above the page when the server offers it, and only then', async () => {
    configure();
    const offered = await open(true, { ...NO_BRIEFING, offered: true, newCount: 3 });
    shown?.detectChanges();
    expect(offered.querySelector('main #briefing-banner')?.textContent).toContain('3');

    const quiet = await open();
    shown?.detectChanges();
    expect(quiet.querySelector('#briefing-banner')).toBeNull();
  });

  afterEach(() => {
    shown = undefined;
    TestBed.resetTestingModule();
    globalThis.localStorage.clear();
  });

  it('renders header, navigation, the page outlet and footer', async () => {
    const host = await create();

    expect(host.querySelector('app-header')).not.toBeNull();
    expect(host.querySelector('app-nav')).not.toBeNull();
    expect(host.querySelector('main#main-content router-outlet')).not.toBeNull();
    expect(host.querySelector('app-footer')).not.toBeNull();
  });

  it('starts reading the open notifications once, for the bell in the header', async () => {
    const host = await create();

    expect(host.querySelector('app-header app-notification-bell #header-notifications')).not.toBeNull();
  });

  it('stops reading the open notifications when the frame ends, and reads again for the next sign-in', async () => {
    const host = await create();
    expect(host).not.toBeNull();
    TestBed.resetTestingModule();
    configure();

    const again = await open();

    expect(again.querySelector('#header-notifications')).not.toBeNull();
  });

  it('carries the assistant bar outside the page outlet, so it stays on every page', async () => {
    const host = await create();

    expect(host.querySelector('app-assistant-bar')).not.toBeNull();
    expect(host.querySelector('main#main-content app-assistant-bar')).toBeNull();
  });

  it('asks for the start greeting once per page view: not again for a new frame in the same view (a new sign-in), but again after a reload', async () => {
    configure();
    const http = TestBed.inject(HttpTestingController);
    const first = TestBed.createComponent(ShellComponent);
    await render(first);
    expect(http.match({ method: 'POST', url: WELCOME_URL })).toHaveLength(1);
    first.destroy();

    const second = TestBed.createComponent(ShellComponent);
    await render(second);
    expect(http.match({ method: 'POST', url: WELCOME_URL })).toHaveLength(0);
    second.destroy();

    TestBed.resetTestingModule();
    configure();
    await render(TestBed.createComponent(ShellComponent));
    expect(TestBed.inject(HttpTestingController).match({ method: 'POST', url: WELCOME_URL })).toHaveLength(1);
  });

  it('puts the profile and below it the settings into the bottom group of the rail, like the sister product', async () => {
    const host = await create();

    const bottom = Array.from(host.querySelectorAll('app-nav .nav-bottom a'));
    expect(bottom.map((link) => link.getAttribute('href'))).toEqual(['/profile', '/settings']);
    expect(bottom[0].getAttribute('aria-label')).toBe('My Profile');
    expect(host.querySelector('app-nav .nav-main a[href="/profile"]')).toBeNull();
    expect(host.querySelector('app-nav .nav-main a[href="/settings"]')).toBeNull();
  });

  describe('note language', () => {
    const noteLanguageTexts = (): string[] => TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl as string);

    it('reports the UI language to the server when the frame opens, and reads or writes no general settings', async () => {
      configure();
      TestBed.inject(LanguageService).language.set('fr' satisfies UiLanguage);

      await open(false);

      const http = TestBed.inject(HttpTestingController);
      const put = http.expectOne({ method: 'PUT', url: FOLLOW_URL });
      expect(put.request.body).toEqual({ language: 'fr' });
      put.flush(null, { status: 204, statusText: 'No Content' });
      http.expectNone(SETTINGS_URL);
      expect(noteLanguageTexts()).toEqual([]);
    });

    it('reports again at every frame and after a new page load, with nothing kept in the browser', async () => {
      configure();
      TestBed.inject(LanguageService).language.set('it' satisfies UiLanguage);
      await open();

      await open(false);
      TestBed.inject(HttpTestingController).expectOne({ method: 'PUT', url: FOLLOW_URL }).flush(null, { status: 204, statusText: 'No Content' });

      TestBed.resetTestingModule();
      configure();
      TestBed.inject(LanguageService).language.set('fr' satisfies UiLanguage);
      await open(false);

      const put = TestBed.inject(HttpTestingController).expectOne({ method: 'PUT', url: FOLLOW_URL });
      expect(put.request.body).toEqual({ language: 'fr' });
      put.flush(null, { status: 204, statusText: 'No Content' });
    });

    it('shows an error toast when the report fails, and reports again at the next frame', async () => {
      configure();
      TestBed.inject(LanguageService).language.set('fr' satisfies UiLanguage);
      await open(false);
      TestBed.inject(HttpTestingController).expectOne({ method: 'PUT', url: FOLLOW_URL }).flush(null, { status: 500, statusText: 'Error' });

      expect(noteLanguageTexts().map((text) => text.slice(0, NOTE_LANGUAGE_ERROR_START.length))).toEqual([NOTE_LANGUAGE_ERROR_START]);

      await open();
    });

    it('says nothing when the session has ended (401)', async () => {
      configure();
      await open(false);
      TestBed.inject(HttpTestingController).expectOne({ method: 'PUT', url: FOLLOW_URL }).flush(null, { status: 401, statusText: 'Unauthorized' });

      expect(noteLanguageTexts()).toEqual([]);
    });
  });
});
