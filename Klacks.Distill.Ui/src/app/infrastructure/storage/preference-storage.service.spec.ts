// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { TestBed } from '@angular/core/testing';
import { StorageKeys } from '../../domain/constants/storage-keys.constants';
import { toAudioDeviceId } from '../../domain/helpers/audio-device-id.helper';
import { toSeenUntilTimestamp } from '../../domain/helpers/seen-mark.helper';
import { PreferenceStorageService } from './preference-storage.service';

describe('PreferenceStorageService', () => {
  let storage: PreferenceStorageService;

  beforeEach(() => {
    globalThis.localStorage.clear();
    storage = TestBed.inject(PreferenceStorageService);
  });

  afterEach(() => {
    vi.restoreAllMocks();
    globalThis.localStorage.clear();
  });

  it('writes and reads the language and the theme', () => {
    storage.write(StorageKeys.LANGUAGE, 'de');
    storage.write(StorageKeys.THEME, 'dark');

    expect(storage.read(StorageKeys.LANGUAGE)).toBe('de');
    expect(storage.read(StorageKeys.THEME)).toBe('dark');
    expect(storage.read(StorageKeys.LANGUAGE)).not.toBeNull();
  });

  it('writes and reads the seen-until timestamp of the dashboard', () => {
    storage.write(StorageKeys.NOTES_SEEN_UNTIL, toSeenUntilTimestamp(Date.UTC(2026, 10, 28, 9, 30)));

    expect(storage.read(StorageKeys.NOTES_SEEN_UNTIL)).toBe('2026-11-28T09:30:00.000Z');
  });

  it('writes, reads and removes the chosen microphone', () => {
    const deviceId = toAudioDeviceId('abc123');
    expect(deviceId).not.toBeNull();
    storage.write(StorageKeys.AUDIO_INPUT_DEVICE, deviceId as NonNullable<typeof deviceId>);
    expect(storage.read(StorageKeys.AUDIO_INPUT_DEVICE)).toBe('abc123');

    storage.remove(StorageKeys.AUDIO_INPUT_DEVICE);

    expect(storage.read(StorageKeys.AUDIO_INPUT_DEVICE)).toBeNull();
  });

  it('writes and reads the speech pause and the switch for speech interruption', () => {
    storage.write(StorageKeys.SPEECH_PAUSE_MS, '1500');
    storage.write(StorageKeys.BARGE_IN, 'on');

    expect(storage.read(StorageKeys.SPEECH_PAUSE_MS)).toBe('1500');
    expect(storage.read(StorageKeys.BARGE_IN)).toBe('on');
  });

  it('removes nothing, without throwing, when the browser storage throws', () => {
    vi.spyOn(Storage.prototype, 'removeItem').mockImplementation(() => {
      throw new Error('blocked');
    });

    expect(() => storage.remove(StorageKeys.AUDIO_INPUT_DEVICE)).not.toThrow();
  });

  it('reads nothing and writes nothing, without throwing, when the browser storage throws', () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });

    expect(() => storage.write(StorageKeys.NOTES_SEEN_UNTIL, toSeenUntilTimestamp(0))).not.toThrow();
    expect(storage.read(StorageKeys.NOTES_SEEN_UNTIL)).toBeNull();
  });

  it('writes, reads and removes the offset of the assistant bar', () => {
    storage.write(StorageKeys.ASSISTANT_BAR_OFFSET, '-40,-120');
    expect(storage.read(StorageKeys.ASSISTANT_BAR_OFFSET)).toBe('-40,-120');

    storage.remove(StorageKeys.ASSISTANT_BAR_OFFSET);

    expect(storage.read(StorageKeys.ASSISTANT_BAR_OFFSET)).toBeNull();
  });

  it('writes, reads and removes the folded state of the assistant bar', () => {
    storage.write(StorageKeys.ASSISTANT_BAR_COLLAPSED, 'collapsed');
    expect(storage.read(StorageKeys.ASSISTANT_BAR_COLLAPSED)).toBe('collapsed');

    storage.remove(StorageKeys.ASSISTANT_BAR_COLLAPSED);

    expect(storage.read(StorageKeys.ASSISTANT_BAR_COLLAPSED)).toBeNull();
  });

  it('writes and reads the marker that the note language was aligned', () => {
    storage.write(StorageKeys.NOTE_LANGUAGE_ALIGNED, 'aligned');

    expect(storage.read(StorageKeys.NOTE_LANGUAGE_ALIGNED)).toBe('aligned');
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

    const writeNotesAsSeenMark = (): void => {
      // @ts-expect-error -- the seen-until mark is a timestamp made by toSeenUntilTimestamp, never free text
      storage.write(StorageKeys.NOTES_SEEN_UNTIL, JSON.stringify(notes));
    };

    const writeFreeTextAsDevice = (): void => {
      // @ts-expect-error -- the microphone is an id made by toAudioDeviceId, never free text
      storage.write(StorageKeys.AUDIO_INPUT_DEVICE, JSON.stringify(notes));
    };

    const writeFreeTextAsPause = (): void => {
      // @ts-expect-error -- the speech pause is a number of milliseconds, never free text
      storage.write(StorageKeys.SPEECH_PAUSE_MS, 'a note');
    };
    const writeFreeTextAsBargeIn = (): void => {
      // @ts-expect-error -- speech interruption is "on" or "off", never free text
      storage.write(StorageKeys.BARGE_IN, 'a note');
    };

    for (const attempt of [writeFreeTextAsPause, writeFreeTextAsBargeIn, writeFreeTextAsDevice, writeNotesAsTheme, writeNotesAsLanguage, writeThemeAsLanguage, writeLanguageAsTheme, writeNotesAsSeenMark]) {
      expect(attempt).toBeTypeOf('function');
    }
    expect(writeAnyString).toBeTypeOf('function');
  });
});
