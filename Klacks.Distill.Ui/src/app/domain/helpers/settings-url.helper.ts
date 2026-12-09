// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tells whether a router address is the settings page (where the AI is set up), whatever fragment or query it carries.
 * @param url - The address as the router reports it
 */
import { AppPaths } from '../constants/app-paths.constants';

const PATH_END = /[?#]/;
const SEGMENT_SEPARATOR = '/';

export function isSettingsUrl(url: string): boolean {
  const [path] = url.split(PATH_END);
  return path.split(SEGMENT_SEPARATOR).filter((segment) => segment !== '')[0] === AppPaths.SETTINGS;
}
