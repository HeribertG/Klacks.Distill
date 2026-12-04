// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ThirdPartyLicencePart } from './third-party-licence-part.interface';
import { ThirdPartyLicenceText } from './third-party-licence-text.interface';

export interface ThirdPartyLicenceCatalogue {
  readonly sections: readonly ThirdPartyLicencePart[];
  readonly texts: readonly ThirdPartyLicenceText[];
}
