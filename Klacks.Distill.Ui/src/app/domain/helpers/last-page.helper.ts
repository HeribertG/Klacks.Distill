// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The number of the last page of a paged list (the first page when the list is empty).
 * @param totalCount - The number of rows of the whole list
 * @param pageSize - The number of rows per page
 */
import { FIRST_PAGE } from '../constants/paging.constants';

export function lastPageOf(totalCount: number, pageSize: number): number {
  return Math.max(FIRST_PAGE, Math.ceil(totalCount / pageSize));
}
