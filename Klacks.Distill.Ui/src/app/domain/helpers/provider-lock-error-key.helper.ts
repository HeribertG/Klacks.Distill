// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Names the i18n key of the text for a provider change the IT lock refused: a 403 whose problem details carry the title
 * "providerSettingsLocked" (a company server where the IT set the AI providers). Every other 403 (a stale session, the
 * recovery way) gives null, so the caller keeps its own text. Only the title is read.
 * @param status - HTTP status of the failed request
 * @param body - The error body the HttpClient gave, of unknown shape
 */
import { HttpStatus } from '../constants/http-status.constants';

export const PROVIDER_SETTINGS_LOCKED_TITLE = 'providerSettingsLocked';
export const PROVIDER_SETTINGS_LOCKED_KEY = 'ai-settings.provider.locked';

const TITLE_FIELD = 'title';

export function providerLockErrorKey(status: number, body: unknown): string | null {
  if (status !== HttpStatus.FORBIDDEN || typeof body !== 'object' || body === null) return null;
  return (body as Record<string, unknown>)[TITLE_FIELD] === PROVIDER_SETTINGS_LOCKED_TITLE ? PROVIDER_SETTINGS_LOCKED_KEY : null;
}
