// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ThirdPartyLicencesDialogComponent } from './third-party-licences-dialog.component';

describe('ThirdPartyLicencesDialogComponent', () => {
  let fixture: ComponentFixture<ThirdPartyLicencesDialogComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;
  let activeModal: { close: ReturnType<typeof vi.fn> };

  const open = async (): Promise<void> => {
    activeModal = { close: vi.fn() };
    TestBed.configureTestingModule({
      imports: [ThirdPartyLicencesDialogComponent],
      providers: [provideHttpClient(), provideHttpClientTesting(), { provide: NgbActiveModal, useValue: activeModal }, englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ThirdPartyLicencesDialogComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const choose = async (section: string): Promise<void> => {
    (host.querySelector(`#third-party-section-${section}`) as HTMLButtonElement).click();
    await settle(fixture);
  };

  afterEach(() => http.verify());

  it('is titled, shows the web interface first and says it is loading until the text arrives', async () => {
    await open();

    expect(textOf(host.querySelector('#third-party-licences-title'))).toBe('Licences of the components used');
    expect(host.querySelector('#third-party-section-web')?.getAttribute('aria-pressed')).toBe('true');
    expect(host.querySelector('#third-party-loading')).not.toBeNull();

    http.expectOne('/assets/licences/web.txt').flush('Package: rxjs\nLicense: Apache-2.0');
    await settle(fixture);

    expect(host.querySelector('#third-party-text')?.textContent).toBe('Package: rxjs\nLicense: Apache-2.0');
  });

  it('shows the text as plain text, never as markup', async () => {
    await open();

    http.expectOne('/assets/licences/web.txt').flush('<b id="injected">x</b>');
    await settle(fixture);

    expect(host.querySelector('#injected')).toBeNull();
    expect(host.querySelector('#third-party-text')?.textContent).toBe('<b id="injected">x</b>');
  });

  it('reads the server and the helper programs when they are chosen, each file once', async () => {
    await open();
    http.expectOne('/assets/licences/web.txt').flush('web');
    await settle(fixture);

    await choose('server');
    http.expectOne('/assets/licences/server.txt').flush('server');
    await settle(fixture);
    expect(host.querySelector('#third-party-text')?.textContent).toBe('server');

    await choose('helpers');
    http.expectOne('/assets/licences/helpers.txt').flush('helpers');
    await settle(fixture);
    expect(host.querySelector('#third-party-text')?.textContent).toBe('helpers');

    await choose('web');
    http.expectNone('/assets/licences/web.txt');
    expect(host.querySelector('#third-party-text')?.textContent).toBe('web');
  });

  it('says when a file cannot be read and reads it again on the next choice', async () => {
    await open();

    http.expectOne('/assets/licences/web.txt').flush('missing', { status: 404, statusText: 'Not Found' });
    await settle(fixture);
    expect(host.querySelector('#third-party-failed')).not.toBeNull();

    await choose('web');
    http.expectOne('/assets/licences/web.txt').flush('web');
    await settle(fixture);
    expect(host.querySelector('#third-party-text')?.textContent).toBe('web');
  });

  it('closes with its one button', async () => {
    await open();
    http.expectOne('/assets/licences/web.txt').flush('web');

    (host.querySelector('#third-party-close') as HTMLButtonElement).click();

    expect(activeModal.close).toHaveBeenCalledTimes(1);
  });
});
