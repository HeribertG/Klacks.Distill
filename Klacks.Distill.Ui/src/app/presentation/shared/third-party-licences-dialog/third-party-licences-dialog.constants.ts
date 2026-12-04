// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ThirdPartyLicenceSection } from '../../../domain/models/licences/third-party-licence-section.type';

export const THIRD_PARTY_LICENCES_TITLE_ID = 'third-party-licences-title';

export const SECTION_LABEL_KEYS: Readonly<Record<ThirdPartyLicenceSection, string>> = {
  web: 'third-party.section.web',
  server: 'third-party.section.server',
  helpers: 'third-party.section.helpers',
};

export const SECTION_HINT_KEYS: Readonly<Record<ThirdPartyLicenceSection, string>> = {
  web: 'third-party.hint.web',
  server: 'third-party.hint.server',
  helpers: 'third-party.hint.helpers',
};
