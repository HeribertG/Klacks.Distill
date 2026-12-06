// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads, writes and removes the eleven non-secret preferences (language, theme, the "seen until" timestamp of the dashboard,
 * the chosen microphone, the speech pause, the switch for speech interruption, the offset of the assistant bar, whether it is folded to its round icon and the marker
 * that the note language was aligned with the UI language, the number of the opening of the start greeting used last, the ids of the opened explanations) in localStorage. Every access is guarded: in a private window or with blocked
 * site data the storage throws or is missing, and the app must work without it. The key is typed to the allowed keys and the value to the allowed values of that key
 * (language codes, theme names, an ISO timestamp made by toSeenUntilTimestamp, a device id made by toAudioDeviceId, a number
 * of milliseconds, "on" or "off", two whole numbers "x,y", "collapsed", "aligned", "0", "1" or "2", ids of explanations made by toExpandedExplanationsValue), so no page can store anything else (notes,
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

  remove(key: StorageKey): void {
    try {
      globalThis.localStorage?.removeItem(key);
    } catch {
      return;
    }
  }
}
