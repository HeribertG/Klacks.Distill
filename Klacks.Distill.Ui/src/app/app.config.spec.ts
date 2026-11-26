// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ApplicationInitStatus } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { TranslateService } from '@ngx-translate/core';
import { appConfig } from './app.config';

describe('appConfig', () => {
  afterEach(() => {
    document.documentElement.removeAttribute('lang');
    document.documentElement.removeAttribute('data-theme');
    TestBed.resetTestingModule();
  });

  it('translates in the browser language and applies the theme before the first page', async () => {
    TestBed.configureTestingModule({ providers: appConfig.providers });

    await TestBed.inject(ApplicationInitStatus).donePromise;

    const expected = navigator.language.toLowerCase().startsWith('de') ? 'Speichern' : 'Save';
    expect(TestBed.inject(TranslateService).instant('common.save')).toBe(expected);
    expect(['light', 'dark']).toContain(document.documentElement.getAttribute('data-theme'));
    expect(document.documentElement.lang).toBe(navigator.language.toLowerCase().startsWith('de') ? 'de' : 'en');
  });
});
