// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and writes the two non-secret preferences (language, theme) in localStorage. Every access is guarded: in a private
 * window or with blocked site data the storage throws or is missing, and the app must work without it. The key is typed
 * to the allowed keys, so no page can store anything else (notes, mail) in the browser.
 * @param key - One of the allowed preference keys
 */
import { Injectable } from '@angular/core';
import { StorageKey } from '../../domain/models/preferences/storage-key.type';

@Injectable({ providedIn: 'root' })
export class PreferenceStorageService {
  read(key: StorageKey): string | null {
    try {
      return globalThis.localStorage?.getItem(key) ?? null;
    } catch {
      return null;
    }
  }

  write(key: StorageKey, value: string): void {
    try {
      globalThis.localStorage?.setItem(key, value);
    } catch {
      return;
    }
  }
}
