// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { LinkedDeviceSession } from '../../domain/models/linked-devices/linked-device-session.interface';
import { helperOf } from '../../testing/linked-devices.testing';
import { LinkedDevicesPageService } from './linked-devices-page.service';

const HELPERS_URL = '/api/linked-device-helpers';
const SESSIONS_URL = '/api/linked-device-sessions';
const RESTART_URL = '/api/linked-device-sessions/acc-1/restart';
const SESSION: LinkedDeviceSession = {
  accountId: 'acc-1',
  network: 'WhatsApp',
  running: false,
  connected: false,
  lastServerTrafficUtc: null,
  notified: 4,
  state: 'Idle',
  bannedUntilUtc: null,
  restartsStopped: true,
  helperVersion: '1.0.0',
  helperBuiltUtc: '2026-11-30T10:00:00Z',
};

describe('LinkedDevicesPageService', () => {
  let http: HttpTestingController;
  let service: LinkedDevicesPageService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), LinkedDevicesPageService] });
    http = TestBed.inject(HttpTestingController);
    service = TestBed.inject(LinkedDevicesPageService);
  });

  afterEach(() => http.verify());

  describe('the helper list', () => {
    it('is not usable and says it is checking while it loads, and reads only once at a time', () => {
      service.loadHelpers();
      service.loadHelpers();
      const request = http.expectOne({ method: 'GET', url: HELPERS_URL });

      expect(service.isUsable('WhatsApp')).toBe(false);
      expect(service.unavailableKey('WhatsApp')).toBe('linked-device.helper.checking');

      request.flush([helperOf('WhatsApp'), helperOf('Signal', { available: false, reason: 'NoHello' })]);

      expect(service.isUsable('WhatsApp')).toBe(true);
      expect(service.unavailableKey('WhatsApp')).toBeNull();
      expect(service.unavailableKey('Signal')).toBe('linked-device.helper.reason.no-hello');
    });

    it.each([
      ['NotConfigured', 'linked-device.helper.reason.not-installed'],
      ['PathNotAbsolute', 'linked-device.helper.reason.not-installed'],
      ['FileMissing', 'linked-device.helper.reason.not-installed'],
      ['Writable', 'linked-device.helper.reason.writable'],
      ['HashMismatch', 'linked-device.helper.reason.hash-mismatch'],
      ['WrongNetwork', 'linked-device.helper.reason.wrong-network'],
      ['UnsupportedContract', 'linked-device.helper.reason.unsupported-contract'],
      ['SomethingNew', 'linked-device.helper.reason.unknown'],
    ])('names the reason %s', (reason, key) => {
      service.loadHelpers();
      http.expectOne(HELPERS_URL).flush([helperOf('WhatsApp', { available: false, reason } as never)]);

      expect(service.unavailableKey('WhatsApp')).toBe(key);
    });

    it('says the check failed when the list could not be read, and unknown for a network the list misses', () => {
      service.loadHelpers();
      http.expectOne(HELPERS_URL).flush(null, { status: 500, statusText: 'error' });
      expect(service.unavailableKey('Signal')).toBe('linked-device.helper.check-failed');

      service.loadHelpers();
      http.expectOne(HELPERS_URL).flush([helperOf('WhatsApp')]);
      expect(service.unavailableKey('Signal')).toBe('linked-device.helper.reason.unknown');
    });
  });

  describe('the sessions and the restart', () => {
    it('finds the session of an account', () => {
      service.loadSessions();
      http.expectOne(SESSIONS_URL).flush([SESSION]);

      expect(service.sessionOf('acc-1')).toEqual(SESSION);
      expect(service.sessionOf('acc-2')).toBeNull();
    });

    it('restarts once at a time and reads the sessions again', () => {
      service.restart('acc-1');
      service.restart('acc-1');
      expect(service.restarting().has('acc-1')).toBe(true);

      http.expectOne({ method: 'POST', url: RESTART_URL }).flush(null, { status: 204, statusText: 'No Content' });

      expect(service.restarting().has('acc-1')).toBe(false);
      http.expectOne(SESSIONS_URL).flush([]);
    });

    it.each([
      [404, 'linked-device.session.restart-unknown'],
      [409, 'linked-device.session.restart-not-stopped'],
    ])('keeps a text for a refused restart (%s) until the next one', (code, key) => {
      service.restart('acc-1');
      http.expectOne(RESTART_URL).flush({ kind: 'NotStopped' }, { status: code, statusText: 'refused' });
      http.expectOne(SESSIONS_URL).flush([]);

      expect(service.restartErrors()['acc-1']).toBe(key);

      service.restart('acc-1');
      expect(service.restartErrors()['acc-1']).toBeUndefined();
      http.expectOne(RESTART_URL).flush(null, { status: 204, statusText: 'No Content' });
      http.expectOne(SESSIONS_URL).flush([]);
    });

    it('leaves no text on a 401', () => {
      service.restart('acc-1');
      http.expectOne(RESTART_URL).flush(null, { status: 401, statusText: 'unauthorised' });

      expect(service.restartErrors()['acc-1']).toBeUndefined();
    });
  });
});
