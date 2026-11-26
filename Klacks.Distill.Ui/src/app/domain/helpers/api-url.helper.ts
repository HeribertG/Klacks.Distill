// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether a request URL is an API call of Distill (same origin, path below /api).
 * @param url - The URL as passed to HttpClient (Distill always uses absolute paths such as /api/notes)
 */
import { ApiRoutes } from '../constants/api-routes.constants';

const QUERY_OR_FRAGMENT = /[?#]/;

export function isApiUrl(url: string): boolean {
  return url === ApiRoutes.PREFIX || url.startsWith(`${ApiRoutes.PREFIX}/`) || url.startsWith(`${ApiRoutes.PREFIX}?`);
}

/**
 * The path of a URL without its query and fragment.
 * @param url - A path as the app uses it, for example /api/session?x=1
 */
export function pathWithoutQuery(url: string): string {
  return url.split(QUERY_OR_FRAGMENT)[0];
}
