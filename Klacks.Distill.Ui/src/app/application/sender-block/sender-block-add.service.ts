// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Makes a rule of the sender blocklist from a mail note, for the dialog "Solche nicht mehr in Distill": one POST, no retry, and
 * the answer as the texts the dialog shows (the twin rule at the field of the word in the subject; the note is no usable mail, is
 * gone, the list is full, the session was signed in with a recovery code, Distill does not answer) or that the session ended (no
 * text then). The server takes the sender from the stored note, never from the browser. Provided by the dialog.
 * @param request - The note, the optional word in the subject (null for every subject) and whether the whole domain is hidden
 */
import { HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { catchError, map, Observable, of } from 'rxjs';
import { SenderBlockErrorKeys } from '../../domain/constants/sender-block-error-keys.constants';
import { SENDER_BLOCK_WRITE_OK, senderBlockFailure } from '../../domain/helpers/sender-block-failure.helper';
import { SenderBlockRuleRequest } from '../../domain/models/sender-block/sender-block-rule-request.interface';
import { SenderBlockWriteResult } from '../../domain/models/sender-block/sender-block-write-result.interface';
import { DataSenderBlockRulesService } from '../../infrastructure/api/data-sender-block-rules.service';
import { statusOf } from '../shared/http-status.helper';

@Injectable()
export class SenderBlockAddService {
  private readonly api = inject(DataSenderBlockRulesService);

  add(request: SenderBlockRuleRequest): Observable<SenderBlockWriteResult> {
    return this.api.add(request).pipe(
      map(() => SENDER_BLOCK_WRITE_OK),
      catchError((error: unknown) =>
        of(senderBlockFailure(statusOf(error), error instanceof HttpErrorResponse ? error.error : null, SenderBlockErrorKeys.NOTE_NOT_FOUND)),
      ),
    );
  }
}
