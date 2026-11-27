// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { THEME_OPTIONS } from '../../domain/constants/theme-options.constants';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { ThemeService } from './theme.service';

const SISTER_PRODUCT_ORDER = ['light', 'klacks', 'dark', 'high-contrast', 'blue', 'warm', 'oled', 'dimmed'];

describe('ThemeService', () => {
  const setup = (stored: string | null, systemPrefersDark: boolean | null) => {
    const view = document.defaultView as Window & typeof globalThis;
    if (systemPrefersDark === null) {
      Object.defineProperty(view, 'matchMedia', { value: undefined, configurable: true, writable: true });
    } else {
      Object.defineProperty(view, 'matchMedia', {
        value: vi.fn().mockReturnValue({ matches: systemPrefersDark }),
        configurable: true,
        writable: true,
      });
    }
    const storage = { read: vi.fn().mockReturnValue(stored), write: vi.fn() };
    TestBed.configureTestingModule({ providers: [{ provide: PreferenceStorageService, useValue: storage }] });
    return { storage, service: TestBed.inject(ThemeService) };
  };

  afterEach(() => {
    vi.restoreAllMocks();
    document.documentElement.removeAttribute('data-theme');
    TestBed.resetTestingModule();
  });

  it('offers the eight themes of the sister product in its order, each with a translation key', () => {
    expect(THEME_OPTIONS.map((option) => option.value)).toEqual(SISTER_PRODUCT_ORDER);
    expect(THEME_OPTIONS.map((option) => option.labelKey)).toEqual(SISTER_PRODUCT_ORDER.map((value) => `theme.${value}`));
  });

  it.each(SISTER_PRODUCT_ORDER)('applies a stored %s choice as data-theme on the html element', (stored) => {
    const { service } = setup(stored, false);

    service.start();

    expect(service.theme()).toBe(stored);
    expect(document.documentElement.getAttribute('data-theme')).toBe(stored);
  });

  it('follows a dark system preference when nothing is stored, and stores nothing at start', () => {
    const { service, storage } = setup(null, true);

    service.start();

    expect(service.theme()).toBe('dark');
    expect(storage.write).not.toHaveBeenCalled();
  });

  it('uses light when nothing is stored and the browser cannot tell', () => {
    const { service } = setup(null, null);

    expect(service.theme()).toBe('light');
  });

  it('uses the system rule for an unknown stored value', () => {
    const { service } = setup('sepia', true);

    expect(service.theme()).toBe('dark');
  });

  it('switches to the chosen theme and stores the choice', () => {
    const { service, storage } = setup('light', false);
    service.start();

    service.setTheme('klacks');

    expect(service.theme()).toBe('klacks');
    expect(document.documentElement.getAttribute('data-theme')).toBe('klacks');
    expect(storage.write).toHaveBeenCalledWith(StorageKeys.THEME, 'klacks');
    expect(StorageKeys.THEME).toBe('distill.theme');
  });
});
