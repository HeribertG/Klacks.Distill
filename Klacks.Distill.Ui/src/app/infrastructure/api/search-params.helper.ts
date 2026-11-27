// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Adds the search text of a list request as the query parameter "search": trimmed, and left out when it is blank.
 * @param params - The other query parameters of the request
 * @param search - The search text as typed; undefined when there is none
 */
import { HttpParams } from '@angular/common/http';

const SEARCH_PARAMETER = 'search';

export function withSearch(params: HttpParams, search: string | undefined): HttpParams {
  const trimmed = search?.trim();
  return trimmed ? params.set(SEARCH_PARAMETER, trimmed) : params;
}
