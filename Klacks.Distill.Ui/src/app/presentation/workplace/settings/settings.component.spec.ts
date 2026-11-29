// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { modelOf, providerOf, settingsOf } from '../../../testing/ai-settings.testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { SettingsComponent } from './settings.component';

const ACCOUNTS = '/api/source-accounts';
const SYNC_LOG = '/api/llm/models/sync-log?limit=20';

describe('SettingsComponent', () => {
  let harness: RouterTestingHarness;
  let host: HTMLElement;
  let http: HttpTestingController;
  let scrolled: Element[];

  const answer = (): void => {
    http.expectOne('/api/llm/providers').flush([providerOf()]);
    http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
    http.expectOne('/api/settings').flush(settingsOf());
    http.expectOne(SYNC_LOG).flush([]);
    http.expectOne(ACCOUNTS).flush([]);
  };

  const open = async (url = '/settings', answerNow = true): Promise<void> => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([{ path: 'settings', component: SettingsComponent }]),
        englishTranslation(),
      ],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    harness = await RouterTestingHarness.create();
    await harness.navigateByUrl(url);
    host = harness.routeNativeElement as HTMLElement;
    await settle(harness.fixture);
    if (answerNow) await answerAll();
  };

  const answerAll = async (): Promise<void> => {
    answer();
    await settle(harness.fixture);
  };

  const header = (index: number): HTMLButtonElement => host.querySelectorAll<HTMLButtonElement>('button.section-header')[index];
  const body = (id: string): HTMLElement => host.querySelector(`#${id}`) as HTMLElement;

  beforeEach(() => {
    scrolled = [];
    Element.prototype.scrollIntoView = function (this: Element): void {
      scrolled.push(this);
    };
  });

  afterEach(() => {
    try {
      TestBed.inject(NgbModal).dismissAll();
      http.verify();
    } finally {
      TestBed.resetTestingModule();
    }
  });

  it('has the headline "Settings" and two sections in this order: the AI and the accounts', async () => {
    await open();

    expect(textOf(host.querySelector('h1'))).toBe('Settings');
    expect(Array.from(host.querySelectorAll('button.section-header')).map((button) => textOf(button))).toEqual(['AI', 'Accounts']);
    expect(body('settings-section-ai').querySelector('app-ai-settings')).not.toBeNull();
    expect(body('settings-section-accounts').querySelector('app-accounts-card')).not.toBeNull();
  });

  it('loads the AI lists and the accounts once, when the page opens, and shows the four cards', async () => {
    await open();

    expect(host.querySelectorAll('app-providers-card, app-models-card, app-general-settings-card, app-accounts-card').length).toBe(4);
    expect(textOf(host.querySelector('app-providers-card'))).toContain('DeepSeek');
    expect(textOf(host.querySelector('app-models-card'))).toContain('Chat');
    expect((host.querySelector('#general-budget') as HTMLInputElement).value).toBe('250000');
  });

  it('opens with every section open, each header naming the body it controls', async () => {
    await open();

    expect(header(0).getAttribute('aria-expanded')).toBe('true');
    expect(header(1).getAttribute('aria-expanded')).toBe('true');
    expect(header(0).getAttribute('aria-controls')).toBe('settings-section-ai');
    expect(header(1).getAttribute('aria-controls')).toBe('settings-section-accounts');
    expect(body('settings-section-ai').hidden).toBe(false);
    expect(body('settings-section-accounts').hidden).toBe(false);
  });

  it('closes and opens a section with its header, keeps the other one, and does not load again', async () => {
    await open();

    header(0).click();
    await settle(harness.fixture);
    expect(header(0).getAttribute('aria-expanded')).toBe('false');
    expect(body('settings-section-ai').hidden).toBe(true);
    expect(body('settings-section-accounts').hidden).toBe(false);

    header(0).click();
    await settle(harness.fixture);
    expect(header(0).getAttribute('aria-expanded')).toBe('true');
    expect(body('settings-section-ai').hidden).toBe(false);
    http.expectNone('/api/llm/providers');
    expect(textOf(host.querySelector('app-providers-card'))).toContain('DeepSeek');
  });

  it('offers neither the profile nor the theme nor the language: they stay on the profile page', async () => {
    await open();

    expect(host.querySelector('select')).toBeNull();
    expect(host.querySelector('app-profile-custom-setting, app-profile-password')).toBeNull();
  });

  it('gives the accounts card the anchor "accounts" and does not scroll without the fragment', async () => {
    await open();

    expect(host.querySelector('app-accounts-card')?.id).toBe('accounts');
    expect(scrolled).toEqual([]);
  });

  describe('a link with the fragment "accounts"', () => {
    it('scrolls to the accounts card', async () => {
      await open('/settings#accounts', false);

      expect(scrolled.map((element) => element.id)).toEqual(['accounts']);
      await answerAll();
    });

    it('scrolls once more when both sections have their first answer, because the cards above grow and push the accounts card down', async () => {
      await open('/settings#accounts', false);
      expect(scrolled.length).toBe(1);

      http.expectOne('/api/llm/providers').flush([providerOf()]);
      http.expectOne('/api/llm/models').flush([modelOf({ isDefault: true })]);
      http.expectOne('/api/settings').flush(settingsOf());
      http.expectOne(SYNC_LOG).flush([]);
      await settle(harness.fixture);
      expect(scrolled.length).toBe(1);

      http.expectOne(ACCOUNTS).flush([]);
      await settle(harness.fixture);

      expect(scrolled.map((element) => element.id)).toEqual(['accounts', 'accounts']);
      expect(host.querySelector('#general-budget')).not.toBeNull();
    });

    it('scrolls again also when the lists failed to load, and then never again on its own', async () => {
      await open('/settings#accounts', false);

      http.expectOne('/api/llm/providers').error(new ProgressEvent('error'));
      http.expectOne('/api/llm/models').error(new ProgressEvent('error'));
      http.expectOne('/api/settings').error(new ProgressEvent('error'));
      http.expectOne(SYNC_LOG).error(new ProgressEvent('error'));
      http.expectOne(ACCOUNTS).error(new ProgressEvent('error'));
      await settle(harness.fixture);
      header(0).click();
      await settle(harness.fixture);

      expect(scrolled.map((element) => element.id)).toEqual(['accounts', 'accounts']);
    });

    it('does not scroll a second time when the page was already loaded', async () => {
      await open();
      await harness.navigateByUrl('/settings#accounts');
      await settle(harness.fixture);

      expect(scrolled.map((element) => element.id)).toEqual(['accounts']);
    });

    it('opens the accounts section first when it was closed', async () => {
      await open();
      header(1).click();
      await settle(harness.fixture);
      expect(body('settings-section-accounts').hidden).toBe(true);

      await harness.navigateByUrl('/settings#accounts');
      await settle(harness.fixture);

      expect(header(1).getAttribute('aria-expanded')).toBe('true');
      expect(body('settings-section-accounts').hidden).toBe(false);
      expect(scrolled.map((element) => element.id)).toEqual(['accounts']);
    });

    it('ignores any other fragment', async () => {
      await open('/settings#other');

      expect(scrolled).toEqual([]);
    });
  });
});
