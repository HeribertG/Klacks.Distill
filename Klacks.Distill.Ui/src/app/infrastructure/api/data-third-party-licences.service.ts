// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Reads one licence file of the third-party components as plain text; the files are static assets, open without a session.
 * @param section - Which file: the web interface, the server or the helper programs
 */
import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { THIRD_PARTY_LICENCE_PATHS } from '../../domain/constants/third-party-licences.constants';
import { ThirdPartyLicenceSection } from '../../domain/models/licences/third-party-licence-section.type';

@Injectable({ providedIn: 'root' })
export class DataThirdPartyLicencesService {
  private readonly http = inject(HttpClient);

  text(section: ThirdPartyLicenceSection): Observable<string> {
    return this.http.get(THIRD_PARTY_LICENCE_PATHS[section], { responseType: 'text' });
  }
}
