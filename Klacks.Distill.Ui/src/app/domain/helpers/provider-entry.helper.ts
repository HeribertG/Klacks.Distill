// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Checks of the provider forms against the rules of the API, shared by the dialog that adds and the dialog that edits a
 * provider. Each check returns the i18n key of the first problem or null. The priority is kept as text in the dialog and
 * parsed here: a whole number from PRIORITY_MIN to PRIORITY_MAX, anything else (also an empty field) is null. The address
 * follows the one endpoint rule of the API (providerAddressErrorKey): the length counts the trailing slash the server adds.
 * @param text - The text of the priority field
 * @param entries - The name, the API version and the priority text (and for a new provider the id, the address and whether it needs a key), as typed
 * @param address - The address as typed, or the stored one when nothing was typed; blank is no problem
 * @param requiresApiKey - The provider needs a key (after the save)
 */
import { AiSettingsLimits, API_VERSION_PATTERN, PROVIDER_ID_PATTERN } from '../constants/ai-settings-limits.constants';
import { ProviderAddEntries } from '../models/llm/provider-add-entries.interface';
import { ProviderCommonEntries } from '../models/llm/provider-common-entries.interface';
import { isAbsoluteHttpUrl, isAllowedProviderAddress, storedAddressLength } from './provider-address.helper';

export const PROVIDER_ID_REQUIRED_KEY = 'ai-settings.provider.error.id-required';
export const PROVIDER_NAME_REQUIRED_KEY = 'ai-settings.provider.error.name-required';
export const PROVIDER_ID_INVALID_KEY = 'ai-settings.provider.error.id-invalid';
export const PROVIDER_TOO_LONG_KEY = 'ai-settings.provider.error.too-long';
export const PROVIDER_PRIORITY_INVALID_KEY = 'ai-settings.provider.error.priority';
export const PROVIDER_ADDRESS_NOT_ALLOWED_KEY = 'ai-settings.provider.error.address-not-allowed';
export const PROVIDER_ADDRESS_NOT_URL_KEY = 'ai-settings.provider.error.address';
export const PROVIDER_API_VERSION_INVALID_KEY = 'ai-settings.provider.error.api-version';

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
  const apiVersion = entries.apiVersion.trim();
  const tooLong = name.length > AiSettingsLimits.PROVIDER_NAME_MAX_LENGTH || apiVersion.length > AiSettingsLimits.API_VERSION_MAX_LENGTH;
  if (tooLong) return PROVIDER_TOO_LONG_KEY;
  if (apiVersion !== '' && !API_VERSION_PATTERN.test(apiVersion)) return PROVIDER_API_VERSION_INVALID_KEY;
  return parsePriority(entries.priorityText) === null ? PROVIDER_PRIORITY_INVALID_KEY : null;
}

export function providerAddressErrorKey(address: string, requiresApiKey: boolean): string | null {
  const text = address.trim();
  if (text === '') return null;
  if (storedAddressLength(text) > AiSettingsLimits.BASE_URL_MAX_LENGTH) return PROVIDER_TOO_LONG_KEY;
  if (!isAbsoluteHttpUrl(text)) return PROVIDER_ADDRESS_NOT_URL_KEY;
  return isAllowedProviderAddress(text, requiresApiKey) ? null : PROVIDER_ADDRESS_NOT_ALLOWED_KEY;
}

export function providerAddErrorKey(entries: ProviderAddEntries): string | null {
  const id = entries.providerId.trim();
  if (id === '') return PROVIDER_ID_REQUIRED_KEY;
  if (!PROVIDER_ID_PATTERN.test(id)) return PROVIDER_ID_INVALID_KEY;
  if (id.length > AiSettingsLimits.PROVIDER_ID_MAX_LENGTH) return PROVIDER_TOO_LONG_KEY;
  const common = providerCommonErrorKey(entries);
  if (common !== null) return common;
  return providerAddressErrorKey(entries.baseUrl, entries.requiresApiKey);
}
