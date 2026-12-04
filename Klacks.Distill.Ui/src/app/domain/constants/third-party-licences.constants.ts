// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The three licence files of the third-party components that Distill ships, written by scripts/generate-third-party-licences.mjs:
 * the web interface (npm), the server (NuGet) and the helper programs for linked devices (Go).
 */
import { ThirdPartyLicenceSection } from '../models/licences/third-party-licence-section.type';

export const THIRD_PARTY_LICENCE_SECTIONS: readonly ThirdPartyLicenceSection[] = ['web', 'server', 'helpers'];

export const THIRD_PARTY_LICENCE_PATHS: Readonly<Record<ThirdPartyLicenceSection, string>> = {
  web: '/assets/licences/web.txt',
  server: '/assets/licences/server.txt',
  helpers: '/assets/licences/helpers.txt',
};
