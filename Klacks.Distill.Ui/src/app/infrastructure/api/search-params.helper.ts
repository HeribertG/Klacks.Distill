// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Adds the search text of a list request as the query parameter "search": normalised to what the API accepts (trimmed, at
 * most five words and 100 characters), and left out when it is blank.
 * @param params - The other query parameters of the request
 * @param search - The search text as typed; undefined when there is none
 */
import { HttpParams } from '@angular/common/http';
import { normalizeSearchText } from '../../domain/helpers/search-text.helper';

const SEARCH_PARAMETER = 'search';

export function withSearch(params: HttpParams, search: string | undefined): HttpParams {
  const normalized = normalizeSearchText(search ?? '');
  return normalized ? params.set(SEARCH_PARAMETER, normalized) : params;
}
