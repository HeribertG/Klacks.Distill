// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one step of connecting a Mastodon account that talks to the API: create the account from the instance, the access
 * token, the optional name, the chosen processing mode, the preview switch and the switch for messages from bots and apps in
 * one request. The token only passes through create() into the request body; it is never kept in a signal or a field. One
 * create at a time; a second one while the first runs is ignored, and an account that was created is never created again.
 * Every refusal becomes a MastodonRefusal (see mastodonRefusal); a 401 sets sessionEnded and no text (the sign-in page takes
 * over). After a create the page list is read again. Provided by the Mastodon dialog, which is opened with the page's injector.
 * @param busy - True while the create request runs
 * @param refusal - Why the last create was refused; null when there is none
 * @param created - The answer of the create; null before
 * @param sessionEnded - True after a 401
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { CreateMastodonAccountRequest } from '../../domain/models/mastodon/create-mastodon-account-request.interface';
import { MastodonAccountCreated } from '../../domain/models/mastodon/mastodon-account-created.interface';
import { DataMastodonAccountsService } from '../../infrastructure/api/data-mastodon-accounts.service';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { statusOf } from '../shared/http-status.helper';
import { mastodonRefusal } from './mastodon-refusal.helper';
import { MastodonRefusal } from './mastodon-refusal.interface';
import { CREATE_MASTODON_ERROR_KEYS } from './mastodon-text-keys.constants';

@Injectable()
export class MastodonAddFlowService {
  private readonly api = inject(DataMastodonAccountsService);
  private readonly page = inject(MailboxesPageService);
  private readonly destroyRef = inject(DestroyRef);

  readonly busy = signal(false);
  readonly refusal = signal<MastodonRefusal | null>(null);
  readonly created = signal<MastodonAccountCreated | null>(null);
  readonly sessionEnded = signal(false);

  create(request: CreateMastodonAccountRequest): void {
    if (this.busy() || this.created() !== null) return;
    this.busy.set(true);
    this.refusal.set(null);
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
          if (statusOf(error) === HttpStatus.UNAUTHORIZED) {
            this.sessionEnded.set(true);
            return;
          }
          this.refusal.set(mastodonRefusal(error, CREATE_MASTODON_ERROR_KEYS));
        },
      });
  }

  clearRefusal(): void {
    this.refusal.set(null);
  }
}
