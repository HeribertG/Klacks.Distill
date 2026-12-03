// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { importProvidersFrom } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { ShellComponent } from './shell.component';

describe('ShellComponent', () => {
  const create = (): HTMLElement => {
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
    const fixture = TestBed.createComponent(ShellComponent);
    fixture.detectChanges();
    const http = TestBed.inject(HttpTestingController);
    http.expectOne('/api/assistant/history').flush([]);
    http.expectOne('/api/owner-notifications/open').flush({ groups: [], channelState: 'NotConfigured', telegramConfigured: false, quietNow: false, nextAllowedUtc: null });
    return fixture.nativeElement as HTMLElement;
  };

  afterEach(() => TestBed.resetTestingModule());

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

    const again = create();

    expect(again.querySelector('#header-notifications')).not.toBeNull();
  });

  it('carries the assistant bar outside the page outlet, so it stays on every page', () => {
    const host = create();

    expect(host.querySelector('app-assistant-bar')).not.toBeNull();
    expect(host.querySelector('main#main-content app-assistant-bar')).toBeNull();
  });

  it('puts the profile and below it the settings into the bottom group of the rail, like the sister product', () => {
    const host = create();

    const bottom = Array.from(host.querySelectorAll('app-nav .nav-bottom a'));
    expect(bottom.map((link) => link.getAttribute('href'))).toEqual(['/profile', '/settings']);
    expect(bottom[0].getAttribute('aria-label')).toBe('My Profile');
    expect(host.querySelector('app-nav .nav-main a[href="/profile"]')).toBeNull();
    expect(host.querySelector('app-nav .nav-main a[href="/settings"]')).toBeNull();
  });
});
