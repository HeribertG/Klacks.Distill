// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Stores the owner's "do not ask again" for the open links in Outlook of one Microsoft mailbox (PUT
 * /api/source-accounts/{id}/open-links-declined), for the places outside the card "Konten" that offer it: the setup prompt of a note
 * and the offer at the end of a new Microsoft mailbox. A refusal gives the i18n key of its reason (the mailbox is gone for a 404),
 * none for a 401 (the sign-in page takes over). The service holds no state.
 * @param accountId - The Microsoft mailbox
 * @param declined - True: the notes open Outlook on the web at the inbox instead of offering the setup
 */
import { inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { statusOf } from '../shared/http-status.helper';
import { OPEN_LINKS_DECLINED_ERROR_KEYS } from './mailbox-text-keys.constants';
import { OpenLinksDeclinedChange } from './open-links-declined-change.interface';

@Injectable({ providedIn: 'root' })
export class OpenLinksPreferenceService {
  private readonly api = inject(DataSourceAccountsService);

  setDeclined(accountId: string, declined: boolean): Observable<OpenLinksDeclinedChange> {
    return this.api.setOpenLinksDeclined(accountId, { declined }).pipe(
      map((): OpenLinksDeclinedChange => ({ stored: true, errorKey: null })),
      catchError((error: unknown) => of(refused(error))),
    );
  }
}

function refused(error: unknown): OpenLinksDeclinedChange {
  const status = statusOf(error);
  if (status === HttpStatus.UNAUTHORIZED) return { stored: false, errorKey: null };
  return { stored: false, errorKey: errorKeyFor(status, OPEN_LINKS_DECLINED_ERROR_KEYS) };
}
