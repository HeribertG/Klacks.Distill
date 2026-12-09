// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the calm hint for a speech failure that only means "the speech models are not there yet": still being
 * installed by Distill, or the installation failed and Distill tries again by itself; null for every other kind.
 * @param kind - The failure kind the API named, or null when it named none
 */
import { SpeechModelKeys } from '../constants/speech-error-keys.constants';
import { SpeechFailureKind } from '../constants/speech.constants';

const KEYS: Readonly<Record<string, string>> = {
  [SpeechFailureKind.MODELS_INSTALLING]: SpeechModelKeys.INSTALLING,
  [SpeechFailureKind.MODELS_INSTALL_RETRYING]: SpeechModelKeys.RETRYING,
};

export function speechModelInstallKey(kind: string | null | undefined): string | null {
  return typeof kind === 'string' && Object.hasOwn(KEYS, kind) ? KEYS[kind] : null;
}
