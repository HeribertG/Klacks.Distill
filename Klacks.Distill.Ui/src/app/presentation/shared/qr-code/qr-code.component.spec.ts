// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ComponentFixture, TestBed } from '@angular/core/testing';
import { settle, textOf } from '../../../testing/dom.testing';
import { secretPlacesIn } from '../../../testing/secret-leak.testing';
import { englishTranslation, useEnglish } from '../../../testing/translation.testing';
import { QrCodeComponent } from './qr-code.component';

const QR = '2@AbCdEfGhIjKlMnOpQrStUvWxYz0123456789,secretPublicKey==,identityKey==,advSecret==';
const TOO_LONG = 'x'.repeat(5000);

describe('QrCodeComponent', () => {
  let fixture: ComponentFixture<QrCodeComponent>;
  let host: HTMLElement;
  let consoleSpies: ReturnType<typeof vi.spyOn>[];

  beforeEach(() => {
    consoleSpies = (['log', 'info', 'warn', 'error', 'debug'] as const).map((method) => vi.spyOn(console, method));
    TestBed.configureTestingModule({ imports: [QrCodeComponent], providers: [englishTranslation()] });
    useEnglish();
    fixture = TestBed.createComponent(QrCodeComponent);
    host = fixture.nativeElement as HTMLElement;
  });

  afterEach(() => consoleSpies.forEach((spy) => spy.mockRestore()));

  const show = async (data: string): Promise<void> => {
    fixture.componentRef.setInput('data', data);
    await settle(fixture);
  };

  it('draws the code as an SVG of square modules with a quiet zone, labelled only with the plain text', async () => {
    await show(QR);

    const svg = host.querySelector('svg.qr-code') as SVGSVGElement;
    const size = Number(svg.getAttribute('viewBox')?.split(' ')[2]);
    expect(svg.getAttribute('viewBox')).toBe(`0 0 ${size} ${size}`);
    expect(size).toBeGreaterThanOrEqual(21 + 8);
    expect(svg.getAttribute('role')).toBe('img');
    expect(svg.getAttribute('aria-label')).toBe('QR code for pairing');
    const dark = Array.from(svg.querySelectorAll('rect.qr-dark'));
    expect(dark.length).toBeGreaterThan(0);
    for (const rect of dark) {
      const x = Number(rect.getAttribute('x'));
      const y = Number(rect.getAttribute('y'));
      expect(x).toBeGreaterThanOrEqual(4);
      expect(y).toBeGreaterThanOrEqual(4);
      expect(x).toBeLessThan(size - 4);
      expect(y).toBeLessThan(size - 4);
      expect(rect.getAttribute('width')).toBe('1');
    }
  });

  it('puts the QR string into no attribute and no text, and writes nothing to the console', async () => {
    await show(QR);

    expect(secretPlacesIn(host, QR)).toEqual([]);
    expect(host.innerHTML).not.toContain('secretPublicKey');
    expect(host.querySelector('[style]')).toBeNull();
    consoleSpies.forEach((spy) => expect(spy).not.toHaveBeenCalled());
  });

  it('draws a different code for different data', async () => {
    await show(QR);
    const first = host.querySelector('svg')?.innerHTML;

    await show(`${QR}-next`);

    expect(host.querySelector('svg')?.innerHTML).not.toBe(first);
  });

  it('says it could not draw the code when the data does not fit, without showing the data', async () => {
    await show(TOO_LONG);

    expect(host.querySelector('svg')).toBeNull();
    expect(textOf(host.querySelector('.qr-failed'))).toContain('could not draw the QR code');
    expect(secretPlacesIn(host, TOO_LONG.slice(0, 50))).toEqual([]);
    consoleSpies.forEach((spy) => expect(spy).not.toHaveBeenCalled());
  });
});
