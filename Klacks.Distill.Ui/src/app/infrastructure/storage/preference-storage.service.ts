// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads and writes the two non-secret preferences (language, theme) in localStorage. Every access is guarded: in a private
 * window or with blocked site data the storage throws or is missing, and the app must work without it.
 */
import { Injectable } from '@angular/core';

@Injectable({ providedIn: 'root' })
export class PreferenceStorageService {
  read(key: string): string | null {
    try {
      return globalThis.localStorage?.getItem(key) ?? null;
    } catch {
      return null;
    }
  }

  write(key: string, value: string): void {
    try {
      globalThis.localStorage?.setItem(key, value);
    } catch {
      return;
    }
  }
}
