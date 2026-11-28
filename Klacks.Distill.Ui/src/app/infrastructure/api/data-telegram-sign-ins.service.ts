// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the Telegram sign-in in steps: start for a new account, start a renewal of an existing one, send the code, ask
 * for a new code, send the two-step password, cancel. start, renew, submitCode, resendCode and submitPassword return the whole
 * answer, because the status (200, 201, 202), the body shape, resendAfterSeconds and the headers X-Distill-Remote-Logout and
 * X-Distill-Sign-In are the answer (a failed answer keeps its headers in the HttpErrorResponse). The api_hash, the
 * phone number, the code and the password are only sent in the request body, never received and never part of an address.
 * Nothing here retries a request.
 */
import { HttpClient, HttpResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import {
  ApiRoutes,
  telegramCancelUrl,
  telegramCodeUrl,
  telegramPasswordUrl,
  telegramRenewUrl,
  telegramResendUrl,
} from '../../domain/constants/api-routes.constants';
import { RenewTelegramSignInRequest } from '../../domain/models/telegram/renew-telegram-sign-in-request.interface';
import { StartTelegramSignInRequest } from '../../domain/models/telegram/start-telegram-sign-in-request.interface';
import { SubmitTelegramCodeRequest } from '../../domain/models/telegram/submit-telegram-code-request.interface';
import { SubmitTelegramPasswordRequest } from '../../domain/models/telegram/submit-telegram-password-request.interface';

@Injectable({ providedIn: 'root' })
export class DataTelegramSignInsService {
  private readonly http = inject(HttpClient);

  start(body: StartTelegramSignInRequest): Observable<HttpResponse<unknown>> {
    return this.http.post<unknown>(ApiRoutes.TELEGRAM_SIGN_INS, body, { observe: 'response' });
  }

  renew(accountId: string, body: RenewTelegramSignInRequest): Observable<HttpResponse<unknown>> {
    return this.http.post<unknown>(telegramRenewUrl(accountId), body, { observe: 'response' });
  }

  submitCode(signInId: string, body: SubmitTelegramCodeRequest): Observable<HttpResponse<unknown>> {
    return this.http.post<unknown>(telegramCodeUrl(signInId), body, { observe: 'response' });
  }

  resendCode(signInId: string): Observable<HttpResponse<unknown>> {
    return this.http.post<unknown>(telegramResendUrl(signInId), null, { observe: 'response' });
  }

  submitPassword(signInId: string, body: SubmitTelegramPasswordRequest): Observable<HttpResponse<unknown>> {
    return this.http.post<unknown>(telegramPasswordUrl(signInId), body, { observe: 'response' });
  }

  cancel(signInId: string): Observable<void> {
    return this.http.post<void>(telegramCancelUrl(signInId), null);
  }
}
