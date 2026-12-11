// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The changes a session signed in with a recovery code announced (security review 2026-12-06): the list with their times, and the
 * cancel, which a session that is not restricted may send (it also signs out every restricted session), and the cancel without a session
 * with a current code of the authenticator app (page /cancel-changes, linked from the security alerts; it only cancels and opens no
 * session). acknowledgeNotice confirms the notice of what the sign-in of this session cancelled (F47).
 */
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { PendingSecurityChanges } from '../../domain/models/session/pending-security-changes.interface';
import { DataSessionService } from '../../infrastructure/api/data-session.service';

@Injectable({ providedIn: 'root' })
export class PendingChangesService {
  private readonly api = inject(DataSessionService);

  list(): Observable<PendingSecurityChanges> {
    return this.api.pendingChanges();
  }

  cancel(): Observable<void> {
    return this.api.cancelPendingChanges();
  }

  acknowledgeNotice(): Observable<void> {
    return this.api.acknowledgeSignInCancelNotice();
  }

  cancelWithCode(code: string): Observable<void> {
    return this.api.cancelPendingChangesWithCode({ code });
  }
}
