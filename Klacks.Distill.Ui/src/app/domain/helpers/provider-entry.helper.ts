// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Checks of the provider forms against the rules of the API, shared by the dialog that adds and the dialog that edits a
 * provider. Each check returns the i18n key of the first problem or null. The priority is kept as text in the dialog and
 * parsed here: a whole number from PRIORITY_MIN to PRIORITY_MAX, anything else (also an empty field) is null.
 * @param text - The text of the priority field
 * @param entries - The name, the API version and the priority text (and for a new provider the id and the address), as typed
 */
import { AiSettingsLimits, PROVIDER_ID_PATTERN } from '../constants/ai-settings-limits.constants';
import { ProviderAddEntries } from '../models/llm/provider-add-entries.interface';
import { ProviderCommonEntries } from '../models/llm/provider-common-entries.interface';
import { isAbsoluteHttpUrl, isAllowedNewProviderAddress } from './provider-address.helper';

export const PROVIDER_ID_REQUIRED_KEY = 'ai-settings.provider.error.id-required';
export const PROVIDER_NAME_REQUIRED_KEY = 'ai-settings.provider.error.name-required';
export const PROVIDER_ID_INVALID_KEY = 'ai-settings.provider.error.id-invalid';
export const PROVIDER_TOO_LONG_KEY = 'ai-settings.provider.error.too-long';
export const PROVIDER_PRIORITY_INVALID_KEY = 'ai-settings.provider.error.priority';
export const PROVIDER_ADDRESS_NOT_ALLOWED_KEY = 'ai-settings.provider.error.address-not-allowed';
export const PROVIDER_ADDRESS_NOT_URL_KEY = 'ai-settings.provider.error.address';

export function parsePriority(text: string): number | null {
  const trimmed = text.trim();
  if (trimmed === '') return null;
  const value = Number(trimmed);
  const inRange = value >= AiSettingsLimits.PRIORITY_MIN && value <= AiSettingsLimits.PRIORITY_MAX;
  return Number.isInteger(value) && inRange ? value : null;
}

export function providerCommonErrorKey(entries: ProviderCommonEntries): string | null {
  const name = entries.providerName.trim();
  if (name === '') return PROVIDER_NAME_REQUIRED_KEY;
  const tooLong =
    name.length > AiSettingsLimits.PROVIDER_NAME_MAX_LENGTH || entries.apiVersion.trim().length > AiSettingsLimits.API_VERSION_MAX_LENGTH;
  if (tooLong) return PROVIDER_TOO_LONG_KEY;
  return parsePriority(entries.priorityText) === null ? PROVIDER_PRIORITY_INVALID_KEY : null;
}

export function providerAddErrorKey(entries: ProviderAddEntries): string | null {
  const id = entries.providerId.trim();
  if (id === '') return PROVIDER_ID_REQUIRED_KEY;
  if (!PROVIDER_ID_PATTERN.test(id)) return PROVIDER_ID_INVALID_KEY;
  if (id.length > AiSettingsLimits.PROVIDER_ID_MAX_LENGTH) return PROVIDER_TOO_LONG_KEY;
  const common = providerCommonErrorKey(entries);
  if (common !== null) return common;
  const address = entries.baseUrl.trim();
  if (address === '') return null;
  if (address.length > AiSettingsLimits.BASE_URL_MAX_LENGTH) return PROVIDER_TOO_LONG_KEY;
  if (!isAbsoluteHttpUrl(address)) return PROVIDER_ADDRESS_NOT_URL_KEY;
  return isAllowedNewProviderAddress(address) ? null : PROVIDER_ADDRESS_NOT_ALLOWED_KEY;
}
