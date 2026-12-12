// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { MILLISECONDS_PER_SECOND } from './time.constants';

export const SpeechEngine = {
  NONE: 'None',
  LOCAL_STT: 'LocalStt',
} as const;

export const SpeechCleanupServiceState = {
  NOT_CONFIGURED: 'NotConfigured',
  UNREACHABLE: 'Unreachable',
  READY: 'Ready',
} as const;

export const SpeechReason = {
  NOT_CONFIGURED: 'NotConfigured',
  UNREACHABLE: 'Unreachable',
  REFUSED: 'Refused',
} as const;

export const SpeechFailureKind = {
  UNREACHABLE: 'Unreachable',
  REFUSED: 'Refused',
  BAD_ANSWER: 'BadAnswer',
  MODELS_INSTALLING: 'ModelsInstalling',
  MODELS_INSTALL_RETRYING: 'ModelsInstallRetrying',
} as const;

export const SpeechModelInstallState = {
  INSTALLING: 'Installing',
  READY: 'Ready',
  FAILED_WILL_RETRY: 'FailedWillRetry',
  NOT_NEEDED: 'NotNeeded',
} as const;

export const SynthesisFailure = {
  NOT_CONFIGURED: 'NotConfigured',
  VOICE_NOT_INSTALLED: 'VoiceNotInstalled',
  MODELS_INSTALLING: 'ModelsInstalling',
  MODELS_INSTALL_RETRYING: 'ModelsInstallRetrying',
  BUSY: 'Busy',
  UNREACHABLE: 'Unreachable',
  REFUSED: 'Refused',
  BAD_ANSWER: 'BadAnswer',
  REJECTED: 'Rejected',
  NETWORK: 'Network',
  OTHER: 'Other',
} as const;

export const SpeechLimits = {
  MAX_AUDIO_BYTES: 10_485_760,
  RECORDING_MAX_MS: 5000,
  TARGET_SAMPLE_RATE: 16_000,
  LEVEL_BAR_COUNT: 10,
  LEVEL_GAIN: 4,
  CAPTURE_BUFFER_SAMPLES: 2048,
} as const;

export const AUDIO_MONO_CHANNELS = 1;
export const AUDIO_FIRST_CHANNEL = 0;
export const WAV_MEDIA_TYPE = 'audio/wav';
export const SPEECH_LANGUAGE_PARAMETER = 'language';
export const SPEECH_CORRECT_PARAMETER = 'correct';
export const DEFAULT_AUDIO_DEVICE_ID = 'default';
export const SPEECH_RECORDING_SECONDS = SpeechLimits.RECORDING_MAX_MS / MILLISECONDS_PER_SECOND;
