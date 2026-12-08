// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SignalHelperInstallService } from '../../../../application/linked-devices/signal-helper-install.service';
import { settle, textOf } from '../../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../../testing/translation.testing';
import { SignalHelperInstallComponent } from './signal-helper-install.component';

const INSTALL_URL = '/api/linked-device-helpers/signal/install';

describe('SignalHelperInstallComponent', () => {
  let fixture: ComponentFixture<SignalHelperInstallComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const render = async (update = false): Promise<void> => {
    fixture = TestBed.createComponent(SignalHelperInstallComponent);
    fixture.componentRef.setInput('idPrefix', 'p');
    fixture.componentRef.setInput('update', update);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting(), englishTranslation()] });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('installs, shows progress and the result, and counts the success', async () => {
    await render();
    const button = host.querySelector('#p-install') as HTMLButtonElement;
    expect(button.getAttribute('aria-label')).toBe('Install helper program');

    button.click();
    await settle(fixture);
    expect(button.disabled).toBe(true);
    expect(textOf(host.querySelector('#p-installing'))).toContain('being downloaded and checked');

    http.expectOne({ method: 'POST', url: INSTALL_URL }).flush({ outcome: 'Installed' });
    await settle(fixture);

    expect(textOf(host.querySelector('#p-install-result'))).toBe('The helper program is installed and checked. Signal is ready now.');
    expect(TestBed.inject(SignalHelperInstallService).installs()).toBe(1);
  });

  it('names the update and forgets an old result when it appears again', async () => {
    const service = TestBed.inject(SignalHelperInstallService);
    service.install();
    http.expectOne(INSTALL_URL).flush({ outcome: 'DownloadFailed' });

    await render(true);

    expect((host.querySelector('#p-install') as HTMLButtonElement).getAttribute('aria-label')).toBe('Install new version');
    expect(host.querySelector('#p-install-result')).toBeNull();
  });
});
