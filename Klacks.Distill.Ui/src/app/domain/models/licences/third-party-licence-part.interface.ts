// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ThirdPartyComponent } from './third-party-component.interface';
import { ThirdPartyLicenceSection } from './third-party-licence-section.type';

export interface ThirdPartyLicencePart {
  readonly key: ThirdPartyLicenceSection;
  readonly components: readonly ThirdPartyComponent[];
}
