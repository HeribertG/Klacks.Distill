// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting, TestRequest } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { pollingSettingsOf } from '../../../../testing/ai-settings.testing';
import { dashboardStatus } from '../../../../testing/dashboard.testing';
import { settle, textOf, typeInto } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { PollingSettings } from '../../../../domain/models/settings/polling-settings.interface';
import { PipelineStatus } from '../../../../domain/models/pipeline/pipeline-status.interface';
import { ToastService } from '../../../toast/toast.service';
import { PollingSettingsCardComponent } from './polling-settings-card.component';

const NO_CONTENT = { status: 204, statusText: 'No Content' };
const POLLING = '/api/settings/polling';
const STATUS = '/api/pipeline/status';

describe('PollingSettingsCardComponent', () => {
  let fixture: ComponentFixture<PollingSettingsCardComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (settings: PollingSettings | null = pollingSettingsOf(), status: PipelineStatus = dashboardStatus()): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [PollingSettingsCardComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(PollingSettingsCardComponent);
    host = fixture.nativeElement as HTMLElement;
    fixture.detectChanges();
    answer(settings, status);
    await settle(fixture);
  };

  const answer = (settings: PollingSettings | null, status: PipelineStatus): void => {
    const polling = http.expectOne(POLLING);
    if (settings === null) {
      polling.flush(null, { status: 500, statusText: 'Server Error' });
    } else {
      polling.flush(settings);
    }
    http.expectOne(STATUS).flush(status);
  };

  const interval = (): HTMLInputElement => host.querySelector('#polling-interval') as HTMLInputElement;
  const toggle = (): HTMLInputElement => host.querySelector('#polling-enabled') as HTMLInputElement;
  const alertText = (): string => textOf(host.querySelector('[role="alert"]#polling-error'));
  const putRequest = (): TestRequest => http.expectOne({ method: 'PUT', url: POLLING });
  const typeWithoutCommit = async (value: string): Promise<void> => {
    interval().value = value;
    interval().dispatchEvent(new Event('input', { bubbles: true }));
    await settle(fixture);
  };
  const leaveField = async (): Promise<void> => {
    interval().dispatchEvent(new Event('blur'));
    await settle(fixture);
  };
  const change = async (value: string): Promise<void> => {
    typeInto(interval(), value);
    interval().dispatchEvent(new Event('blur'));
    await settle(fixture);
  };
  const finishSave = (settings: PollingSettings, status: PipelineStatus = dashboardStatus()): void => {
    http.expectOne({ method: 'GET', url: POLLING }).flush(settings);
    http.expectOne(STATUS).flush(status);
  };

  afterEach(() => http.verify());

  describe('the form', () => {
    it('shows the switch on and the stored interval, with the limits in words', async () => {
      await open();

      expect(toggle().checked).toBe(true);
      expect(toggle().getAttribute('role')).toBe('switch');
      expect(interval().value).toBe('15');
      expect(interval().type).toBe('number');
      expect(interval().min).toBe('5');
      expect(interval().max).toBe('1440');
      expect(interval().required).toBe(true);
      const hint = textOf(host.querySelector('#polling-interval-hint'));
      expect(hint).toContain('Whole numbers from 5 to 1,440 are allowed');
      expect(hint).toContain('the default is 15');
    });

    it('shows the switch off when the owner turned it off', async () => {
      await open(pollingSettingsOf({ autoPollingEnabled: false }), dashboardStatus({ pollingEnabled: false }));

      expect(toggle().checked).toBe(false);
      expect(textOf(host.querySelector('#polling-pass-line'))).toContain('Automatic reading is off');
    });

    it('has no save button and is no form', async () => {
      await open();

      expect(host.querySelector('button:not(.explanation-toggle):not(.explanation-speak):not(.explain-ask)')).toBeNull();
      expect(host.querySelector('form')).toBeNull();
    });

    it('shows only its title and an error while the schedule is not loaded: no field', async () => {
      await open(null);

      expect(textOf(host.querySelector('h3'))).toBe('Read automatically');
      expect(host.querySelector('input')).toBeNull();
      expect(host.querySelector('#polling-load-error')).not.toBeNull();
    });

    it('says in words that the server configuration switches the automatic reading off', async () => {
      await open(pollingSettingsOf({ disabledByServer: true }), dashboardStatus({ pollingEnabled: false }));

      expect(textOf(host.querySelector('#polling-server-off'))).toContain('switched off by the server configuration');
      expect(textOf(host.querySelector('#polling-pass-line'))).toContain('Automatic reading is off');
    });
  });

  describe('the line about the last and the next pass', () => {
    it('names the last pass and that the next one is due shortly when its time has passed', async () => {
      await open();

      expect(textOf(host.querySelector('#polling-pass-line'))).toContain('Last pass:');
      expect(textOf(host.querySelector('#polling-pass-line'))).toContain('the next one follows shortly');
    });

    it('names the time of the next pass while it lies ahead', async () => {
      const finished = new Date(Date.now() - 60_000).toISOString();
      const status = dashboardStatus();
      await open(pollingSettingsOf(), { ...status, lastPass: { ...status.lastPass!, finishedUtc: finished } });

      expect(textOf(host.querySelector('#polling-pass-line'))).toContain('next about');
    });

    it('says that no pass has ended since the start', async () => {
      await open(pollingSettingsOf(), dashboardStatus({ lastPass: null }));

      expect(textOf(host.querySelector('#polling-pass-line'))).toContain('No pass has ended since the start');
    });
  });

  describe('the switch', () => {
    it('is saved at once with the stored interval, shows a toast and reloads', async () => {
      await open();

      toggle().checked = false;
      toggle().dispatchEvent(new Event('change'));
      await settle(fixture);

      const request = putRequest();
      expect(request.request.body).toEqual({ autoPollingEnabled: false, pollIntervalMinutes: 15 });
      expect(toggle().getAttribute('aria-disabled')).toBe('true');
      expect(toggle().getAttribute('aria-busy')).toBe('true');
      request.flush(null, NO_CONTENT);
      finishSave(pollingSettingsOf({ autoPollingEnabled: false }), dashboardStatus({ pollingEnabled: false }));
      await settle(fixture);

      expect(toggle().checked).toBe(false);
      expect(toggle().getAttribute('aria-disabled')).toBe('false');
      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Saved.']);
    });

    it('goes back and says so in words when the API refuses it', async () => {
      await open();

      toggle().checked = false;
      toggle().dispatchEvent(new Event('change'));
      await settle(fixture);
      putRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(toggle().checked).toBe(true);
      expect(alertText()).toContain('Distill does not accept this setting');
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });
  });

  describe('when the interval is saved', () => {
    it('sends nothing per keystroke or arrow-key step: an input event alone does not save', async () => {
      await open();

      await typeWithoutCommit('3');
      await typeWithoutCommit('30');
      await typeWithoutCommit('0');
      await typeWithoutCommit('60');

      http.expectNone({ method: 'PUT', url: POLLING });
    });

    it('saves when the field is left, with the switch as stored', async () => {
      await open(pollingSettingsOf({ autoPollingEnabled: false }), dashboardStatus({ pollingEnabled: false }));
      await typeWithoutCommit('30');

      await leaveField();

      const request = putRequest();
      expect(request.request.body).toEqual({ autoPollingEnabled: false, pollIntervalMinutes: 30 });
      request.flush(null, NO_CONTENT);
      finishSave(pollingSettingsOf({ autoPollingEnabled: false, pollIntervalMinutes: 30 }));
    });

    it('saves when Enter is pressed, and the blur that follows sends nothing more', async () => {
      await open();
      await typeWithoutCommit('45');

      interval().dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      await settle(fixture);
      await leaveField();

      const requests = http.match({ method: 'PUT', url: POLLING });
      expect(requests.length).toBe(1);
      expect(requests[0].request.body).toEqual({ autoPollingEnabled: true, pollIntervalMinutes: 45 });
      requests[0].flush(null, NO_CONTENT);
      finishSave(pollingSettingsOf({ pollIntervalMinutes: 45 }));
    });

    it('sends nothing when the committed entry equals the stored interval', async () => {
      await open();

      await leaveField();
      await change('15');

      http.expectNone({ method: 'PUT', url: POLLING });
    });

    it('makes the field read-only while the save runs and sends nothing for a second commit', async () => {
      await open();

      await change('20');
      expect(interval().readOnly).toBe(true);
      expect(interval().getAttribute('aria-busy')).toBe('true');
      await leaveField();

      const requests = http.match({ method: 'PUT', url: POLLING });
      expect(requests.length).toBe(1);
      requests[0].flush(null, NO_CONTENT);
      finishSave(pollingSettingsOf({ pollIntervalMinutes: 20 }));
      await settle(fixture);

      expect(interval().readOnly).toBe(false);
      expect(interval().getAttribute('aria-busy')).toBe('false');
      expect(interval().value).toBe('20');
      expect(TestBed.inject(ToastService).toasts().map((toast) => toast.textOrTpl)).toEqual(['Saved.']);
    });
  });

  describe('checks before sending', () => {
    it('refuses a cleared field and does not turn it into 0', async () => {
      await open();

      await change('');

      http.expectNone({ method: 'PUT', url: POLLING });
      expect(alertText()).toContain('The interval is a whole number from 5 to 1,440 minutes');
    });

    it.each(['4', '1441', '1.5', '-5', '0'])('refuses %s and keeps what was typed', async (value) => {
      await open();

      await change(value);

      http.expectNone({ method: 'PUT', url: POLLING });
      expect(alertText()).toContain('The interval is a whole number');
      expect(interval().value).toBe(value);
      expect(interval().getAttribute('aria-invalid')).toBe('true');
    });

    it('removes the error text as soon as the entry is corrected', async () => {
      await open();
      await change('');
      expect(alertText()).not.toBe('');

      await typeWithoutCommit('10');

      expect(alertText()).toBe('');
    });
  });

  describe('a refused save', () => {
    it('shows the refusal in words and keeps the typed value', async () => {
      await open();

      await change('20');
      putRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      expect(alertText()).toContain('Distill does not accept this setting');
      expect(interval().value).toBe('20');
      expect(interval().readOnly).toBe(false);
      expect(TestBed.inject(ToastService).toasts()).toEqual([]);
    });

    it('says that Distill does not answer when the API is unreachable', async () => {
      await open();

      await change('20');
      putRequest().error(new ProgressEvent('error'));
      await settle(fixture);

      expect(alertText()).toContain('Distill does not answer');
      expect(interval().value).toBe('20');
    });

    it('saves again when the entry is committed anew', async () => {
      await open();
      await change('20');
      putRequest().flush(null, { status: 400, statusText: 'Bad Request' });
      await settle(fixture);

      await change('25');

      expect(alertText()).toBe('');
      const request = putRequest();
      expect(request.request.body).toEqual({ autoPollingEnabled: true, pollIntervalMinutes: 25 });
      request.flush(null, NO_CONTENT);
      finishSave(pollingSettingsOf({ pollIntervalMinutes: 25 }));
    });
  });
});
