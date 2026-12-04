// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Licence texts of the third-party components for the page "Licences of the components used". Each file is read once per page view; a failed read
 * is not kept, so the next opening tries again.
 * @param section - Which file: the web interface, the server or the helper programs
 */
import { inject, Injectable } from '@angular/core';
import { Observable, shareReplay, tap } from 'rxjs';
import { ThirdPartyLicenceSection } from '../../domain/models/licences/third-party-licence-section.type';
import { DataThirdPartyLicencesService } from '../../infrastructure/api/data-third-party-licences.service';

@Injectable({ providedIn: 'root' })
export class ThirdPartyLicencesService {
  private readonly api = inject(DataThirdPartyLicencesService);
  private readonly cache = new Map<ThirdPartyLicenceSection, Observable<string>>();

  text(section: ThirdPartyLicenceSection): Observable<string> {
    const known = this.cache.get(section);
    if (known) return known;
    const read = this.api.text(section).pipe(
      tap({ error: () => this.cache.delete(section) }),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    this.cache.set(section, read);
    return read;
  }
}
