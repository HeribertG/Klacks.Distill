// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { StorageKeys } from '../../constants/storage-keys.constants';
import { AssistantBarCollapsedValue } from '../assistant/assistant-bar-collapsed-value.type';
import { AssistantBarOffsetValue } from '../assistant/assistant-bar-offset-value.type';
import { AudioDeviceId } from '../speech/audio-device-id.type';
import { BargeInValue } from '../speech/barge-in-value.type';
import { ExpandedExplanationsValue } from './expanded-explanations-value.type';
import { GreetingVariantValue } from './greeting-variant-value.type';
import { NoteLanguageAlignedValue } from './note-language-aligned-value.type';
import { SeenUntilTimestamp } from './seen-until-timestamp.type';
import { ThemeMode } from './theme-mode.type';
import { UiLanguage } from './ui-language.type';

export interface PreferenceValues {
  readonly [StorageKeys.LANGUAGE]: UiLanguage;
  readonly [StorageKeys.THEME]: ThemeMode;
  readonly [StorageKeys.NOTES_SEEN_UNTIL]: SeenUntilTimestamp;
  readonly [StorageKeys.AUDIO_INPUT_DEVICE]: AudioDeviceId;
  readonly [StorageKeys.SPEECH_PAUSE_MS]: `${number}`;
  readonly [StorageKeys.BARGE_IN]: BargeInValue;
  readonly [StorageKeys.ASSISTANT_BAR_OFFSET]: AssistantBarOffsetValue;
  readonly [StorageKeys.ASSISTANT_BAR_COLLAPSED]: AssistantBarCollapsedValue;
  readonly [StorageKeys.NOTE_LANGUAGE_ALIGNED]: NoteLanguageAlignedValue;
  readonly [StorageKeys.GREETING_VARIANT]: GreetingVariantValue;
  readonly [StorageKeys.EXPANDED_EXPLANATIONS]: ExpandedExplanationsValue;
}
