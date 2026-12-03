// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of a refused link start or re-link: the kind the API names in the body (helper missing or not verified, a link is
 * already running, not a WhatsApp or Signal account, the account needs no new link) wins; otherwise the key of the status from
 * the given table, then the general text. Nothing of the request (the phone number) is ever part of the answer or of the key.
 * @param error - The failure of the start request
 * @param keys - i18n key per HTTP status
 */
import { HttpErrorResponse } from '@angular/common/http';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { linkRefusalKindOf } from '../../domain/helpers/linked-device-answer.helper';
import { statusOf } from '../shared/http-status.helper';
import { LINK_REFUSAL_KIND_KEYS } from './linked-device-text-keys.constants';

export function linkStartRefusalKey(error: unknown, keys: Readonly<Partial<Record<number, string>>>): string {
  const kind = error instanceof HttpErrorResponse ? linkRefusalKindOf(error.error) : null;
  if (kind !== null && Object.hasOwn(LINK_REFUSAL_KIND_KEYS, kind)) return LINK_REFUSAL_KIND_KEYS[kind];
  return errorKeyFor(statusOf(error), keys);
}
