// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * HTTP client of the setup playbook run: start a run for a kind, read it, end it and pick a provider playbook. The texts come in the
 * given language. A read without a run answers empty and is given as null. No retry: a write is sent once.
 */
import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { map, Observable } from 'rxjs';
import { ApiRoutes } from '../../domain/constants/api-routes.constants';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { SetupPlaybookRun } from '../../domain/models/setup-playbook/setup-playbook-run.interface';

const LANGUAGE_PARAMETER = 'language';

@Injectable({ providedIn: 'root' })
export class DataSetupPlaybookService {
  private readonly http = inject(HttpClient);

  run(language: string): Observable<SetupPlaybookRun | null> {
    return this.http
      .get<SetupPlaybookRun | null>(ApiRoutes.SETUP_PLAYBOOK_RUN, { params: this.inLanguage(language) })
      .pipe(map((run) => run ?? null));
  }

  start(kind: SourceKind, language: string): Observable<SetupPlaybookRun> {
    return this.http.post<SetupPlaybookRun>(ApiRoutes.SETUP_PLAYBOOK_RUN, { kind }, { params: this.inLanguage(language) });
  }

  end(): Observable<void> {
    return this.http.delete<void>(ApiRoutes.SETUP_PLAYBOOK_RUN);
  }

  pick(key: string): Observable<void> {
    return this.http.post<void>(ApiRoutes.SETUP_PLAYBOOK_PROVIDER, { key });
  }

  private inLanguage(language: string): HttpParams {
    return new HttpParams().set(LANGUAGE_PARAMETER, language);
  }
}
