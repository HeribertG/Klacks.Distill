// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { importProvidersFrom } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { TranslateLoader, TranslateModule, TranslateService } from '@ngx-translate/core';
import { BundledTranslateLoader } from '../../../testing/bundled-translate-loader.testing';
import { RecoveryCodesListComponent } from './recovery-codes-list.component';

describe('RecoveryCodesListComponent', () => {
  let fixture: ComponentFixture<RecoveryCodesListComponent>;
  let host: HTMLElement;
  const CODES = ['ABCDE-FGH23', 'JKMNP-QRS45'];

  beforeEach(async () => {
    TestBed.configureTestingModule({
      imports: [RecoveryCodesListComponent],
      providers: [importProvidersFrom(TranslateModule.forRoot({ loader: { provide: TranslateLoader, useClass: BundledTranslateLoader } }))],
    });
    TestBed.inject(TranslateService).use('en');
    fixture = TestBed.createComponent(RecoveryCodesListComponent);
    fixture.componentRef.setInput('codes', CODES);
    fixture.detectChanges();
    await fixture.whenStable();
    host = fixture.nativeElement as HTMLElement;
  });

  afterEach(() => vi.restoreAllMocks());

  it('lists the codes and copies them as lines', async () => {
    const writeText = vi.fn(() => Promise.resolve());
    Object.defineProperty(navigator, 'clipboard', { value: { writeText }, configurable: true });

    expect(Array.from(host.querySelectorAll('li')).map((item) => item.textContent?.trim())).toEqual(CODES);
    (host.querySelector('#recovery-codes-copy') as HTMLButtonElement).click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(writeText).toHaveBeenCalledWith('ABCDE-FGH23\nJKMNP-QRS45\n');
    expect(host.querySelector('.copy-state')?.textContent?.trim()).toBe('Copied.');
  });

  it('downloads the codes as a text file made in the page', () => {
    const createObjectURL = vi.fn(() => 'blob:codes');
    const revokeObjectURL = vi.fn();
    Object.assign(URL, { createObjectURL, revokeObjectURL });
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);

    (host.querySelector('#recovery-codes-download') as HTMLButtonElement).click();

    expect(createObjectURL).toHaveBeenCalledTimes(1);
    expect(click).toHaveBeenCalledTimes(1);
    expect(revokeObjectURL).toHaveBeenCalledWith('blob:codes');
  });

  it('reports the confirmation that the codes are kept', () => {
    expect(fixture.componentInstance.saved()).toBe(false);

    (host.querySelector('#recovery-codes-saved') as HTMLInputElement).click();

    expect(fixture.componentInstance.saved()).toBe(true);
  });
});