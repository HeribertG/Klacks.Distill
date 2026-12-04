// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { ThirdPartyLicenceCatalogue } from '../../../domain/models/licences/third-party-licence-catalogue.interface';

export type LicenceCatalogueState =
  | { readonly kind: 'loading' }
  | { readonly kind: 'failed' }
  | { readonly kind: 'loaded'; readonly catalogue: ThirdPartyLicenceCatalogue };
