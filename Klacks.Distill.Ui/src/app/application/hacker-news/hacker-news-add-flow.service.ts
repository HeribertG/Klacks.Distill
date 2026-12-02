// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one step of connecting a Hacker News account that talks to the API: create the account from the public user name, the
 * optional name, the chosen processing mode and the preview switch in one request. There is no secret in it. One create at a
 * time; a second one while the first runs is ignored, and an account that was created is never created again. Every refusal
 * becomes one i18n key (400 and 413 the name is not accepted, 422 already connected, 424 Hacker News does not know the name or
 * the user has no comment or story yet, 502 Hacker News could not be reached, anything else the general text); a 401 sets
 * sessionEnded and no text (the sign-in page takes over). After a create the page list is read again. Provided by the Hacker
 * News dialog, which is opened with the page's injector.
 * @param busy - True while the create request runs
 * @param refusalKey - i18n key of why the last create was refused; null when there is none
 * @param created - The answer of the create; null before
 * @param sessionEnded - True after a 401
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { CreateHackerNewsAccountRequest } from '../../domain/models/hacker-news/create-hacker-news-account-request.interface';
import { HackerNewsAccountCreated } from '../../domain/models/hacker-news/hacker-news-account-created.interface';
import { DataHackerNewsAccountsService } from '../../infrastructure/api/data-hacker-news-accounts.service';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { statusOf } from '../shared/http-status.helper';
import { CREATE_HACKER_NEWS_ERROR_KEYS } from './hacker-news-text-keys.constants';

@Injectable()
export class HackerNewsAddFlowService {
  private readonly api = inject(DataHackerNewsAccountsService);
  private readonly page = inject(MailboxesPageService);
  private readonly destroyRef = inject(DestroyRef);

  readonly busy = signal(false);
  readonly refusalKey = signal<string | null>(null);
  readonly created = signal<HackerNewsAccountCreated | null>(null);
  readonly sessionEnded = signal(false);

  create(request: CreateHackerNewsAccountRequest): void {
    if (this.busy() || this.created() !== null) return;
    this.busy.set(true);
    this.refusalKey.set(null);
    this.api
      .create(request)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (created) => {
          this.busy.set(false);
          this.created.set(created);
          this.page.load();
        },
        error: (error: unknown) => {
          this.busy.set(false);
          const status = statusOf(error);
          if (status === HttpStatus.UNAUTHORIZED) {
            this.sessionEnded.set(true);
            return;
          }
          this.refusalKey.set(errorKeyFor(status, CREATE_HACKER_NEWS_ERROR_KEYS));
        },
      });
  }

  clearRefusal(): void {
    this.refusalKey.set(null);
  }
}
