// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The rules of the speech settings form. speechSettingsChanged: whether the form differs from what is stored (only the
 * fields that are shown count: with the engine "None" the address and the key are hidden). speechFormErrorKey: the i18n key of
 * the first entry the server would refuse, mirroring its rules (an address is needed for the local engine, https or http to
 * this computer only, at most 500 characters, a key of at most 800 characters); null when all is well.
 * speechSettingsRequest: the body of the save. The address is sent only when it differs from the stored one (never as an
 * empty text, which would delete the address and the key); the key only when one was typed, or "delete the key" instead of it.
 * @param form - What the owner entered
 * @param stored - What the server holds today
 */
import { AiSettingsLimits } from '../constants/ai-settings-limits.constants';
import { SpeechSaveErrorKeys } from '../constants/speech-error-keys.constants';
import { SpeechEngine } from '../constants/speech.constants';
import { SpeechSettingsForm } from '../models/speech/speech-settings-form.interface';
import { SpeechSettings } from '../models/speech/speech-settings.interface';
import { UpdateSpeechSettingsRequest } from '../models/speech/update-speech-settings-request.interface';
import { isAllowedProviderAddress, storedAddressLength } from './provider-address.helper';
import { sameSpeechAddress } from './speech-address.helper';

export function speechSettingsChanged(form: SpeechSettingsForm, stored: SpeechSettings): boolean {
  if (form.engine !== stored.engine) return true;
  if (form.engine === SpeechEngine.NONE) return false;
  return !sameSpeechAddress(form.address, stored.localSttUrl) || form.apiKey.trim() !== '' || form.clearKey;
}

export function speechFormErrorKey(form: SpeechSettingsForm): string | null {
  if (form.engine === SpeechEngine.NONE) return null;
  const address = form.address.trim();
  if (address === '') return SpeechSaveErrorKeys.ADDRESS_REQUIRED;
  if (storedAddressLength(address) > AiSettingsLimits.BASE_URL_MAX_LENGTH) return SpeechSaveErrorKeys.ADDRESS_TOO_LONG;
  if (!isAllowedProviderAddress(address, true)) return SpeechSaveErrorKeys.ADDRESS;
  return form.apiKey.length > AiSettingsLimits.API_KEY_MAX_LENGTH ? SpeechSaveErrorKeys.KEY_TOO_LONG : null;
}

export function speechSettingsRequest(form: SpeechSettingsForm, stored: SpeechSettings): UpdateSpeechSettingsRequest {
  if (form.engine === SpeechEngine.NONE) return { engine: SpeechEngine.NONE };
  const apiKey = form.apiKey.trim();
  return {
    engine: SpeechEngine.LOCAL_STT,
    ...(sameSpeechAddress(form.address, stored.localSttUrl) ? {} : { localSttUrl: form.address.trim() }),
    ...(form.clearKey ? { clearApiKey: true } : apiKey === '' ? {} : { apiKey }),
  };
}
