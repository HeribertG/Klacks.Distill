// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Steps of connecting a Slack account that talk to the API: read the Slack app manifest once (plain text; the dialog shows
 * it and copies it), and create the account from the user token, the chosen processing mode, the preview switch and the
 * switch for messages from bots and apps in one request. The token only passes through create() into the request body; it is never kept in a signal or a field. One
 * create at a time; a second one while the first runs is ignored, and an account that was created is never created again.
 * Every refusal becomes a SlackRefusal (see slackRefusal); a 401 sets sessionEnded and no text (the sign-in page takes
 * over). After a create the page list is read again. Provided by the Slack dialog, which is opened with the page's injector.
 * @param manifest - The manifest text; null until it is read
 * @param manifestState - Whether the manifest is being read, ready or failed
 * @param busy - True while the create request runs
 * @param refusal - Why the last create was refused; null when there is none
 * @param created - The answer of the create; null before
 * @param sessionEnded - True after a 401
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { CreateSlackAccountRequest } from '../../domain/models/slack/create-slack-account-request.interface';
import { SlackAccountCreated } from '../../domain/models/slack/slack-account-created.interface';
import { DataSlackAccountsService } from '../../infrastructure/api/data-slack-accounts.service';
import { MailboxesPageService } from '../mailboxes/mailboxes-page.service';
import { statusOf } from '../shared/http-status.helper';
import { ManifestState } from './manifest-state.type';
import { slackRefusal } from './slack-refusal.helper';
import { SlackRefusal } from './slack-refusal.interface';
import { CREATE_SLACK_ERROR_KEYS } from './slack-text-keys.constants';

@Injectable()
export class SlackAddFlowService {
  private readonly api = inject(DataSlackAccountsService);
  private readonly page = inject(MailboxesPageService);
  private readonly destroyRef = inject(DestroyRef);

  readonly manifest = signal<string | null>(null);
  readonly manifestState = signal<ManifestState>('loading');
  readonly busy = signal(false);
  readonly refusal = signal<SlackRefusal | null>(null);
  readonly created = signal<SlackAccountCreated | null>(null);
  readonly sessionEnded = signal(false);

  loadManifest(): void {
    this.manifestState.set('loading');
    this.api
      .appManifest()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (text) => {
          this.manifest.set(text);
          this.manifestState.set('ready');
        },
        error: (error: unknown) => {
          if (statusOf(error) === HttpStatus.UNAUTHORIZED) {
            this.sessionEnded.set(true);
            return;
          }
          this.manifestState.set('failed');
        },
      });
  }

  create(request: CreateSlackAccountRequest): void {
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
          this.refusal.set(slackRefusal(error, CREATE_SLACK_ERROR_KEYS));
        },
      });
  }

  clearRefusal(): void {
    this.refusal.set(null);
  }
}
