// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Steps of adding a password mailbox: ask the API for the server of a mail address (the address itself never leaves Distill;
 * for an unknown domain the API only asks the DNS for the mail servers of the domain), freeze the server the owner confirmed or corrected, create the mailbox with exactly that server and the password, and
 * test the connection at once through the page service, so the row of the list shows the same result. The password is
 * only passed through into the request body and never kept. One request at a time; a second one is ignored. A 401 sets
 * sessionEnded and no text (the sign-in page takes over). A Microsoft mailbox leaves this flow for the device-code sign-in;
 * a Microsoft mail server typed by hand never reaches the password step (Distill never asks for a Microsoft password). A mailbox
 * Distill cannot read (kind Unsupported) stays on the address step; the dialog says why.
 * Provided by the add dialog, which is opened with the page's injector.
 * @param step - Current step of the dialog
 * @param proposal - Server proposal for the typed address
 * @param server - The confirmed server; the create sends exactly this
 * @param busy - True while the proposal or the create request is open
 * @param errorKey - i18n key of the last refusal; null when there is none
 * @param duplicate - True when the API said this mailbox exists already (422)
 * @param sessionEnded - True after a 401
 * @param accountId - Id of the created mailbox, once created
 * @param testing - True while the connection test of the new mailbox runs
 * @param outcome - Result of that connection test
 * @param endedWithoutResult - True when the test ended without a result (401, or the mailbox is gone)
 */
import { computed, inject, Injectable, signal } from '@angular/core';
import { catchError, defer, EMPTY, map, Observable, of } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../shared/http-status.helper';
import { isMicrosoftMailHost } from '../../domain/helpers/mail-host.helper';
import { MailboxProposal } from '../../domain/models/mailboxes/mailbox-proposal.interface';
import { MailboxServer } from '../../domain/models/mailboxes/mailbox-server.interface';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { MailboxAddStep } from './mailbox-add-step.type';
import { CREATE_ERROR_KEYS, PROPOSAL_ERROR_KEYS } from './mailbox-text-keys.constants';
import { MailboxesPageService } from './mailboxes-page.service';

type FormStep = 'address' | 'server' | 'password';

const MICROSOFT_HOST_KEY = 'mailbox-add.error.microsoft-host';

@Injectable()
export class MailboxAddFlowService {
  private readonly api = inject(DataSourceAccountsService);
  private readonly page = inject(MailboxesPageService);
  private readonly formStep = signal<FormStep>('address');

  readonly proposal = signal<MailboxProposal | null>(null);
  readonly server = signal<MailboxServer | null>(null);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly duplicate = signal(false);
  readonly sessionEnded = signal(false);
  readonly accountId = signal<string | null>(null);

  readonly testing = computed(() => {
    const id = this.accountId();
    return id !== null && this.page.activity()[id] !== undefined;
  });
  readonly outcome = computed(() => {
    const id = this.accountId();
    return id === null ? null : (this.page.results()[id] ?? null);
  });
  readonly endedWithoutResult = computed(() => this.accountId() !== null && !this.testing() && this.outcome() === null);
  readonly step = computed<MailboxAddStep>(() => {
    if (this.accountId() === null) return this.formStep();
    return this.testing() ? 'checking' : 'result';
  });

  propose(address: string): Observable<MailboxProposal | null> {
    return defer(() => {
      if (this.busy()) return EMPTY;
      this.begin();
      return this.api.propose({ address: address.trim() }).pipe(
        map((proposal) => {
          this.busy.set(false);
          this.proposal.set(proposal);
          if (proposal.kind === 'Imap') this.formStep.set('server');
          return proposal;
        }),
        catchError((error: unknown) => {
          this.refused(statusOf(error), PROPOSAL_ERROR_KEYS);
          return of(null);
        }),
      );
    });
  }

  confirmServer(server: MailboxServer): void {
    this.clearError();
    if (isMicrosoftMailHost(server.host)) {
      this.errorKey.set(MICROSOFT_HOST_KEY);
      return;
    }
    this.server.set(server);
    this.formStep.set('password');
  }

  backToServer(): void {
    this.clearError();
    this.formStep.set('server');
  }

  backToAddress(): void {
    this.clearError();
    this.formStep.set('address');
  }

  create(displayName: string, password: string): void {
    const server = this.server();
    if (this.busy() || server === null || this.accountId() !== null) return;
    this.begin();
    this.api.create({ displayName, ...server, password }).subscribe({
      next: (id) => {
        this.busy.set(false);
        this.accountId.set(id);
        this.page.test(id);
      },
      error: (error: unknown) => {
        const status = statusOf(error);
        this.refused(status, CREATE_ERROR_KEYS);
        this.duplicate.set(status === HttpStatus.UNPROCESSABLE_ENTITY);
      },
    });
  }

  private begin(): void {
    this.busy.set(true);
    this.clearError();
  }

  private clearError(): void {
    this.errorKey.set(null);
    this.duplicate.set(false);
  }

  private refused(status: number, keys: Readonly<Partial<Record<number, string>>>): void {
    this.busy.set(false);
    if (status === HttpStatus.UNAUTHORIZED) {
      this.sessionEnded.set(true);
      return;
    }
    this.errorKey.set(errorKeyFor(status, keys));
  }
}
