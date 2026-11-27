// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { PreferenceStorageService } from './preference-storage.service';

describe('PreferenceStorageService', () => {
  let storage: PreferenceStorageService;

  beforeEach(() => {
    globalThis.localStorage.clear();
    storage = TestBed.inject(PreferenceStorageService);
  });

  afterEach(() => {
    globalThis.localStorage.clear();
  });

  it('writes and reads the language and the theme', () => {
    storage.write(StorageKeys.LANGUAGE, 'de');
    storage.write(StorageKeys.THEME, 'dark');

    expect(storage.read(StorageKeys.LANGUAGE)).toBe('de');
    expect(storage.read(StorageKeys.THEME)).toBe('dark');
    expect(storage.read(StorageKeys.LANGUAGE)).not.toBeNull();
  });

  it('does not accept a key outside the allowed preference keys (compile-level proof)', () => {
    const writeForeignKey = (): void => {
      // @ts-expect-error -- only the language and the theme may be stored
      storage.write('distill.notes', 'a note');
    };
    const readForeignKey = (): string | null => {
      // @ts-expect-error -- only the language and the theme may be stored
      return storage.read('distill.notes');
    };

    expect(writeForeignKey).toBeTypeOf('function');
    expect(readForeignKey).toBeTypeOf('function');
  });
});
