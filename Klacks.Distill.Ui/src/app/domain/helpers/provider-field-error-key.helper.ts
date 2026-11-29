// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Names the i18n key of the text for a refused provider request (400) from the field the API names in the "errors" of its
 * problem details (BaseUrl, ApiKey, ProviderName, ApiVersion, Priority, ProviderId). Only the field name is read, never the
 * text of the API. Null when the body names none of them, so the caller keeps its general text.
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { hasProblemDetailsKey } from './problem-details-key.helper';
import {
  PROVIDER_ADDRESS_NOT_ALLOWED_KEY,
  PROVIDER_API_VERSION_INVALID_KEY,
  PROVIDER_ID_INVALID_KEY,
  PROVIDER_NAME_REQUIRED_KEY,
  PROVIDER_PRIORITY_INVALID_KEY,
  PROVIDER_TOO_LONG_KEY,
} from './provider-entry.helper';

const FIELD_KEYS: readonly (readonly [string, string])[] = [
  ['BaseUrl', PROVIDER_ADDRESS_NOT_ALLOWED_KEY],
  ['ApiKey', PROVIDER_TOO_LONG_KEY],
  ['ProviderName', PROVIDER_NAME_REQUIRED_KEY],
  ['ApiVersion', PROVIDER_API_VERSION_INVALID_KEY],
  ['Priority', PROVIDER_PRIORITY_INVALID_KEY],
  ['ProviderId', PROVIDER_ID_INVALID_KEY],
];

export function providerFieldErrorKey(body: unknown): string | null {
  return FIELD_KEYS.find(([field]) => hasProblemDetailsKey(body, field))?.[1] ?? null;
}
