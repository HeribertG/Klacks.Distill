// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { StorageKeys } from '../../constants/storage-keys.constants';
import { AudioDeviceId } from '../speech/audio-device-id.type';
import { SeenUntilTimestamp } from './seen-until-timestamp.type';
import { ThemeMode } from './theme-mode.type';
import { UiLanguage } from './ui-language.type';

export interface PreferenceValues {
  readonly [StorageKeys.LANGUAGE]: UiLanguage;
  readonly [StorageKeys.THEME]: ThemeMode;
  readonly [StorageKeys.NOTES_SEEN_UNTIL]: SeenUntilTimestamp;
  readonly [StorageKeys.AUDIO_INPUT_DEVICE]: AudioDeviceId;
}
