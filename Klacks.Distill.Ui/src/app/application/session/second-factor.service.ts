// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The second factor of the signed-in owner: its state, the step-up that renews the freshness of this session, the set-up and
 * confirmation of the authenticator, its removal (local mode only) and new recovery codes. The key of a set-up and the recovery codes
 * pass straight through to the caller, which shows them once; nothing here keeps them.
 */
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { SecondFactorStatus } from '../../domain/models/session/second-factor-status.interface';
import { StepUpRequest } from '../../domain/models/session/step-up-request.interface';
import { TotpEnrolment } from '../../domain/models/session/totp-enrolment.interface';
import { DataSessionService } from '../../infrastructure/api/data-session.service';

@Injectable({ providedIn: 'root' })
export class SecondFactorService {
  private readonly api = inject(DataSessionService);

  status(): Observable<SecondFactorStatus> {
    return this.api.secondFactor();
  }

  stepUp(request: StepUpRequest): Observable<void> {
    return this.api.stepUp(request);
  }

  startEnrolment(currentCode?: string): Observable<TotpEnrolment> {
    return this.api.startTotpEnrolment(currentCode);
  }

  confirmEnrolment(code: string): Observable<readonly string[]> {
    return this.api.confirmTotp({ code }).pipe(map((answer) => answer.recoveryCodes));
  }

  disable(code: string): Observable<void> {
    return this.api.disableTotp({ code });
  }

  renewRecoveryCodes(currentCode?: string): Observable<readonly string[]> {
    return this.api.renewRecoveryCodes(currentCode).pipe(map((answer) => answer.recoveryCodes));
  }
}
