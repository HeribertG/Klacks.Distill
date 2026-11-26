// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { PreferenceStorageService } from '../../infrastructure/storage/preference-storage.service';
import { ThemeService } from './theme.service';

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

  it('applies a stored dark choice as data-theme on the html element', () => {
    const { service } = setup('dark', false);

    service.start();

    expect(service.theme()).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
  });

  it('follows a dark system preference when nothing is stored', () => {
    const { service } = setup(null, true);

    expect(service.theme()).toBe('dark');
  });

  it('uses light when nothing is stored and the browser cannot tell', () => {
    const { service } = setup(null, null);

    expect(service.theme()).toBe('light');
  });

  it('uses the system rule for an unknown stored value', () => {
    const { service } = setup('sepia', true);

    expect(service.theme()).toBe('dark');
  });

  it('toggles from light to dark and stores the choice', () => {
    const { service, storage } = setup('light', false);
    service.start();

    service.toggle();

    expect(service.theme()).toBe('dark');
    expect(document.documentElement.getAttribute('data-theme')).toBe('dark');
    expect(storage.write).toHaveBeenCalledWith(StorageKeys.THEME, 'dark');
    expect(StorageKeys.THEME).toBe('distill.theme');
  });
});
