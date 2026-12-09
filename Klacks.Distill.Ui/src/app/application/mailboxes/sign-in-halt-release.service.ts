// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Releases one more connection test of a mailbox that Distill halted after three rejected passwords. The release is the owner's
 * deliberate click; it allows exactly one try.
 * @param accountId - The id of the halted mailbox
 */
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';

@Injectable({ providedIn: 'root' })
export class SignInHaltReleaseService {
  private readonly api = inject(DataSourceAccountsService);

  release(accountId: string): Observable<void> {
    return this.api.releaseSignInHalt(accountId);
  }
}
