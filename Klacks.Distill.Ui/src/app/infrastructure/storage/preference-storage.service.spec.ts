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

  it('does not accept a value that is not an allowed preference value of that key (compile-level proof)', () => {
    const notes = [{ title: 'a note', body: 'mail text' }];
    const writeNotesAsTheme = (): void => {
      // @ts-expect-error -- the theme is 'light' or 'dark', never free text
      storage.write(StorageKeys.THEME, JSON.stringify(notes));
    };
    const writeNotesAsLanguage = (): void => {
      // @ts-expect-error -- the language is a language code, never free text
      storage.write(StorageKeys.LANGUAGE, JSON.stringify(notes));
    };
    const writeThemeAsLanguage = (): void => {
      // @ts-expect-error -- a theme name is not a language code
      storage.write(StorageKeys.LANGUAGE, 'dark');
    };
    const writeLanguageAsTheme = (): void => {
      // @ts-expect-error -- a language code is not a theme name
      storage.write(StorageKeys.THEME, 'de');
    };
    const writeAnyString = (value: string): void => {
      // @ts-expect-error -- a plain string is not an allowed value either
      storage.write(StorageKeys.THEME, value);
    };

    for (const attempt of [writeNotesAsTheme, writeNotesAsLanguage, writeThemeAsLanguage, writeLanguageAsTheme]) {
      expect(attempt).toBeTypeOf('function');
    }
    expect(writeAnyString).toBeTypeOf('function');
  });
});
