// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads the catalogue of the third-party components and their licence texts; it is a static asset, open without a session.
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { THIRD_PARTY_LICENCES_CATALOGUE_PATH } from '../../domain/constants/third-party-licences.constants';
import { ThirdPartyLicenceCatalogue } from '../../domain/models/licences/third-party-licence-catalogue.interface';

@Injectable({ providedIn: 'root' })
export class DataThirdPartyLicencesService {
  private readonly http = inject(HttpClient);

  catalogue(): Observable<ThirdPartyLicenceCatalogue> {
    return this.http.get<ThirdPartyLicenceCatalogue>(THIRD_PARTY_LICENCES_CATALOGUE_PATH);
  }
}
