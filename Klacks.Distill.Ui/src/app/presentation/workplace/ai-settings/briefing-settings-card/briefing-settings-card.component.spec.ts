// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { briefingSettingsOf } from '../../../../testing/ai-settings.testing';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { BriefingSettings } from '../../../../domain/models/settings/briefing-settings.interface';
import { ToastService } from '../../../toast/toast.service';
import { BriefingSettingsCardComponent } from './briefing-settings-card.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const SETTINGS = '/api/settings/briefing';

describe('BriefingSettingsCardComponent', () => {
  let fixture: ComponentFixture<BriefingSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (settings: BriefingSettings | null = briefingSettingsOf()): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [BriefingSettingsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(BriefingSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    const request = http.expectOne(SETTINGS);
    if (settings === null) {
      request.flush(null, { status: 500, statusText: 'Server Error' });
    } else {
      request.flush(settings);
    }
    await settle(fixture);
  };

  const pause = (): HTMLInputElement => host.querySelector('#briefing-pause') as HTMLInputElement;
  const toggle = (): HTMLInputElement => host.querySelector('#briefing-sentence') as HTMLInputElement;
  const errorText = (): string => textOf(host.querySelector('#briefing-settings-error'));

  afterEach(() => http.verify());

  it('shows the stored switch and pause with the labels the owner knows', async () => {
    await open(briefingSettingsOf({ sentenceEnabled: false, pauseHours: 5 }));

    expect(textOf(host.querySelector('#briefing-settings-title'))).toBe('Overview');
    expect(toggle().checked).toBe(false);
    expect(pause().value).toBe('5');
  });

  it('saves the switch at once with the stored pause and shows a toast', async () => {
    await open();
    const success = vi.spyOn(TestBed.inject(ToastService), 'showSuccess');

    toggle().click();
    await settle(fixture);
    const put = http.expectOne({ method: 'PUT', url: SETTINGS });
    expect(put.request.body).toEqual({ sentenceEnabled: false, pauseHours: 3 });
    put.flush(null, NO_CONTENT);
    http.expectOne({ method: 'GET', url: SETTINGS }).flush(briefingSettingsOf({ sentenceEnabled: false }));
    await settle(fixture);

    expect(success).toHaveBeenCalled();
  });

  it('saves the pause when the field is left, with the stored switch', async () => {
    await open();

    typeInto(pause(), '6');
    pause().dispatchEvent(new Event('blur'));
    await settle(fixture);

    const put = http.expectOne({ method: 'PUT', url: SETTINGS });
    expect(put.request.body).toEqual({ sentenceEnabled: true, pauseHours: 6 });
    put.flush(null, NO_CONTENT);
    http.expectOne({ method: 'GET', url: SETTINGS }).flush(briefingSettingsOf({ pauseHours: 6 }));
    await settle(fixture);
  });

  it.each(['0', '25', '2.5', ''])('refuses the pause %j inline and sends nothing', async (value) => {
    await open();

    typeInto(pause(), value);
    pause().dispatchEvent(new Event('blur'));
    await settle(fixture);

    http.expectNone({ method: 'PUT', url: SETTINGS });
    expect(errorText()).not.toBe('');
    expect(pause().getAttribute('aria-invalid')).toBe('true');
  });

  it('puts the switch back and says so when the server refuses it', async () => {
    await open();

    toggle().click();
    await settle(fixture);
    http.expectOne({ method: 'PUT', url: SETTINGS }).flush(null, { status: 400, statusText: 'Bad Request' });
    await settle(fixture);

    expect(toggle().checked).toBe(true);
    expect(errorText()).not.toBe('');
  });

  it('shows the load failure', async () => {
    await open(null);

    expect(host.querySelector('#briefing-settings-load-error')).not.toBeNull();
    expect(host.querySelector('#briefing-sentence')).toBeNull();
  });
});
