// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and writes the three non-secret preferences (language, theme, and the "seen until" timestamp of the dashboard) in
 * localStorage. Every access is guarded: in a private window or with blocked site data the storage throws or is missing,
 * and the app must work without it. The key is typed to the allowed keys and the value to the allowed values of that key
 * (language codes, theme names, an ISO timestamp made by toSeenUntilTimestamp), so no page can store anything else (notes,
 * mail) in the browser.
 * @param key - One of the allowed preference keys
 * @param value - One of the allowed values of that key
 */
import { Injectable } from '@angular/core';
import { PreferenceValues } from '../../domain/models/preferences/preference-values.interface';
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

  write<TKey extends StorageKey>(key: TKey, value: PreferenceValues[TKey]): void {
    try {
      globalThis.localStorage?.setItem(key, value);
    } catch {
      return;
    }
  }
}
