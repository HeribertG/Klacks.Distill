// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The catalogue of the third-party components for the page "Licences of the components used". It is read once per page view;
 * a failed read is not kept, so the next visit tries again.
 */
import { inject, Injectable } from '@angular/core';
import { Observable, shareReplay, tap } from 'rxjs';
import { ThirdPartyLicenceCatalogue } from '../../domain/models/licences/third-party-licence-catalogue.interface';
import { DataThirdPartyLicencesService } from '../../infrastructure/api/data-third-party-licences.service';

@Injectable({ providedIn: 'root' })
export class ThirdPartyLicencesService {
  private readonly api = inject(DataThirdPartyLicencesService);
  private cached: Observable<ThirdPartyLicenceCatalogue> | null = null;

  catalogue(): Observable<ThirdPartyLicenceCatalogue> {
    this.cached ??= this.api.catalogue().pipe(
      tap({ error: () => (this.cached = null) }),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.cached;
  }
}
