// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { ThirdPartyLicenceCatalogue } from '../../../domain/models/licences/third-party-licence-catalogue.interface';
import { settle, textOf } from '../../../testing/dom.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { ThirdPartyLicencesComponent } from './third-party-licences.component';

const CATALOGUE_PATH = '/assets/licences/third-party-licences.json';

const catalogue: ThirdPartyLicenceCatalogue = {
  sections: [
    {
      key: 'web',
      components: [
        { name: '@angular/core', version: '22.3.0', licence: 'MIT', textIds: [0] },
        { name: 'rxjs', version: '7.8.2', licence: 'Apache-2.0', textIds: [1] },
      ],
    },
    { key: 'server', components: [{ name: 'MailKit', version: '4.18.1', licence: 'MIT', textIds: [0] }] },
    { key: 'helpers', components: [{ name: 'go.mau.fi/whatsmeow', version: 'v0.0.0', licence: 'MPL-2.0', textIds: [2] }] },
  ],
  texts: [
    { id: 0, licence: 'MIT', usedBy: ['@angular/core', 'MailKit'], text: 'The MIT License\n\nPermission is hereby granted' },
    { id: 1, licence: 'Apache-2.0', usedBy: ['rxjs'], text: 'Apache License' },
    { id: 2, licence: 'MPL-2.0', usedBy: ['go.mau.fi/whatsmeow'], text: '<b id="injected">Mozilla</b>' },
  ],
};

describe('ThirdPartyLicencesComponent', () => {
  let fixture: ComponentFixture<ThirdPartyLicencesComponent>;
  let host: HTMLElement;
  let http: HttpTestingController;

  const open = async (): Promise<void> => {
    TestBed.configureTestingModule({
      imports: [ThirdPartyLicencesComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting(), englishTranslation()],
    });
    useEnglish();
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(ThirdPartyLicencesComponent);
    host = fixture.nativeElement as HTMLElement;
    await settle(fixture);
  };

  const loaded = async (): Promise<void> => {
    await open();
    http.expectOne(CATALOGUE_PATH).flush(catalogue);
    await settle(fixture);
  };

  afterEach(() => http.verify());

  it('is titled with a heading and says it is loading until the catalogue arrives', async () => {
    await open();

    expect(textOf(host.querySelector('h1'))).toBe('Licences of the components used');
    expect(host.querySelector('#third-party-loading')).not.toBeNull();

    http.expectOne(CATALOGUE_PATH).flush(catalogue);
  });

  it('numbers one section per part and lists its components in a table', async () => {
    await loaded();

    const headings = Array.from(host.querySelectorAll('h2')).map(textOf);
    expect(headings).toEqual(['1. Web interface', '2. Server', '3. Helper programs', '4. Speech models', '5. Licence texts']);

    const webRows = Array.from(host.querySelectorAll('#third-party-part-web tbody tr')).map((row) =>
      Array.from(row.querySelectorAll('td')).map(textOf),
    );
    expect(webRows).toEqual([
      ['@angular/core', '22.3.0', 'MIT'],
      ['rxjs', '7.8.2', 'Apache-2.0'],
    ]);
  });

  it('shows every licence text once with the components it applies to, as plain text', async () => {
    await loaded();

    const texts = host.querySelectorAll('#third-party-texts article');
    expect(texts.length).toBe(3);
    expect(textOf(texts[0].querySelector('h3'))).toBe('MIT');
    expect(textOf(texts[0].querySelector('.used-by'))).toBe('Applies to: @angular/core, MailKit');
    expect(host.querySelector('#injected')).toBeNull();
    expect(texts[2].querySelector('.licence-text')?.textContent).toBe('<b id="injected">Mozilla</b>');
  });

  it('lists the two speech models with their authors and licences, links to the model and the licence, and the restrictions', async () => {
    await loaded();

    const rows = Array.from(host.querySelectorAll('#third-party-speech-models tbody tr')).map((row) =>
      Array.from(row.querySelectorAll('td')).map(textOf),
    );
    expect(rows).toEqual([
      ['Parakeet TDT 0.6B v3 (int8)', 'NVIDIA Corporation', 'CC-BY-4.0'],
      ['Supertonic 3 (int8)', 'Supertone Inc.', 'BigScience OpenRAIL-M'],
    ]);
    const licenceLink = host.querySelector('#third-party-model-licence-supertonic');
    expect(licenceLink?.getAttribute('href')).toBe('https://www.licenses.ai/ai-pubs-open-rails-vz1');
    expect(licenceLink?.getAttribute('rel')).toBe('noopener noreferrer');
    expect(host.querySelector('#third-party-model-parakeet')?.getAttribute('href')).toBe(
      'https://huggingface.co/nvidia/parakeet-tdt-0.6b-v3',
    );
    expect(textOf(host.querySelector('#third-party-speech-models-restrictions'))).toContain('use-based restrictions');
  });

  it('says when the catalogue cannot be read', async () => {
    await open();

    http.expectOne(CATALOGUE_PATH).flush('missing', { status: 404, statusText: 'Not Found' });
    await settle(fixture);

    expect(host.querySelector('#third-party-failed')).not.toBeNull();
  });

  it('leads back to the licence page', async () => {
    await loaded();

    expect(host.querySelector('#third-party-back-link')?.getAttribute('href')).toBe('/licence');
  });
});
