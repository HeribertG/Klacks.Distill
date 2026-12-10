// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Data flow of the card "Konten" of the settings page (mailboxes and chat accounts): the list, a connection test per account (its result in plain words of the account's kind), delete and
 * the password change of a password mailbox, which is followed by a connection test, and the change of its connection settings
 * (changeConnection: the API tests the new settings first and stores them only when the test connected; only a stored change
 * becomes the result of the row and reads the list again, a test of settings that were not stored is only handed back). A mailbox
 * runs one action at a time (test, password change, connection change or delete); a second request for the same mailbox is ignored, so nothing is sent twice. Nothing
 * here changes the mailbox on the mail server; delete removes only Distill's own rows. The new password only passes
 * through changePassword or changeConnection into the request body and is never stored here. A 401 shows nothing (the sign-in page takes
 * over). A 404 on any action puts one message on the page, which a reload of the list does not clear (the next action
 * does, also adding a mailbox or a new sign-in through clearActionError), and reads the list again. Provided by the page
 * component, so everything ends with the page. microsoftSignInReady asks the proposal of an address whether the Microsoft
 * sign-in is set up; when it is not, or the question fails, it says so on the page and answers false. renewSlackToken sends
 * a new Slack key (renewMastodonToken: a new Mastodon key; both only passed through into the request body) and changeProcessingMode the mode and the switches of a
 * chat account, changeAppearance the name and the icon of any account (the name first, then the icon, each only when
 * it is given; it reads the list again after any refusal but a 401, because the name may already be stored), and
 * changeStepBackWhenRead whether the notes of an account step back once read (changeStepBackWhenAnswered: once answered), changeOpenLinksDeclined the "do not ask again"
 * for the open links in Outlook of a Microsoft mailbox; each counts
 * as the one action of the account, read the list again after success, after a 404 (which also
 * puts the gone message on the page) and after a 409, and give no text for a 401. testAfterKeyRenewal is the test the page
 * runs after a stored Slack key; when it fails, the account is listed in keyStoredIds until its next action, so the row can
 * say that the key is stored although the check failed. A Telegram account whose removal could not end Distill's own
 * Telegram session (header 'failed') leaves a notice on the page (noticeKey) that says where to end it, and so does a WhatsApp or
 * Signal account whose linked device could not be logged out (the notice names Linked devices on the phone); the next action,
 * also clearActionError, removes it.
 * @param accounts - Mailboxes as the API listed them last
 * @param loading - True while the list is read
 * @param answered - True once a read of the list worked, so accounts is no longer only the empty start value
 * @param loadErrorKey - i18n key of the error of the last list read; null when it worked
 * @param activity - Per mailbox id the action that runs on it at the moment (absent when none)
 * @param results - Per mailbox id the result of its last connection test
 * @param staleErrorIds - Ids of accounts whose test worked but whose list entry still shows an error of a failed attempt (a
 *   Slack warning does not count, see lastAttemptFailed)
 * @param keyStoredIds - Ids of Slack accounts whose new key is stored but whose check right after it failed
 * @param actionErrorKey - i18n key of the page message about a failed action; null when there is none
 * @param noticeKey - i18n key of a notice after a finished action; null when there is none
 * @param gone - True once the page has ended; dialogs that share this service use it to close themselves
 */
import { DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { catchError, defer, EMPTY, finalize, map, Observable, of, switchMap, tap } from 'rxjs';
import { HttpStatus } from '../../domain/constants/http-status.constants';
import { MAIL_KIND } from '../../domain/constants/source-kinds.constants';
import { isLinkedDeviceKind } from '../../domain/helpers/linked-device-network.helper';
import { SourceKind } from '../../domain/models/mailboxes/source-kind.type';
import { errorKeyFor } from '../../domain/helpers/error-key.helper';
import { statusOf } from '../shared/http-status.helper';
import { SourceAccountSummary } from '../../domain/models/mailboxes/source-account-summary.interface';
import { UpdateProcessingModeRequest } from '../../domain/models/mailboxes/update-processing-mode-request.interface';
import { ChangeMailboxConnectionRequest } from '../../domain/models/mailboxes/change-mailbox-connection-request.interface';
import { MailboxConnectionChange } from '../../domain/models/mailboxes/mailbox-connection-change.interface';
import { DataMastodonAccountsService } from '../../infrastructure/api/data-mastodon-accounts.service';
import { DataSlackAccountsService } from '../../infrastructure/api/data-slack-accounts.service';
import { DataSourceAccountsService } from '../../infrastructure/api/data-source-accounts.service';
import { mastodonRefusal } from '../mastodon/mastodon-refusal.helper';
import { RENEW_MASTODON_ERROR_KEYS } from '../mastodon/mastodon-text-keys.constants';
import { slackRefusal } from '../slack/slack-refusal.helper';
import { PROCESSING_MODE_ERROR_KEYS, RENEW_SLACK_ERROR_KEYS } from '../slack/slack-text-keys.constants';
import { LoadedResource } from '../shared/loaded-resource';
import { RELOAD_AFTER_STATUSES } from '../shared/reload-after-statuses.constants';
import { MailboxActivity } from './mailbox-activity.type';
import { lastAttemptFailed } from './mailbox-state.helper';
import { MailboxPasswordChange } from './mailbox-password-change.interface';
import { MailboxConnectionSave } from './mailbox-connection-save.interface';
import { failureOutcome, toOutcome } from './mailbox-test-outcome.helper';
import { MailboxTestOutcome } from './mailbox-test-outcome.interface';
import { AccountAppearanceChange } from './account-appearance-change.interface';
import { AccountAppearanceSave } from './account-appearance-save.interface';
import { ProcessingModeChange } from './processing-mode-change.interface';
import { MastodonTokenRenewal } from './mastodon-token-renewal.interface';
import { SlackTokenRenewal } from './slack-token-renewal.interface';
import { StepBackChange } from './step-back-change.interface';
import { OpenLinksDeclinedChange } from './open-links-declined-change.interface';
import {
  ACCOUNT_APPEARANCE_ERROR_KEYS,
  DELETE_ERROR_KEYS,
  LINKED_DEVICE_REMOTE_LOGOUT_FAILED_KEY,
  MAILBOX_CONNECTION_ERROR_KEYS,
  MAILBOX_GONE_KEY,
  MAILBOX_PASSWORD_ERROR_KEYS,
  REMOTE_LOGOUT_FAILED_KEY,
  STEP_BACK_ERROR_KEYS,
  OPEN_LINKS_DECLINED_ERROR_KEYS,
  SWITCH_CHECK_FAILED_KEY,
  SWITCH_NOT_READY_KEY,
  TEST_ERROR_KEYS,
} from './mailbox-text-keys.constants';

const withoutId = <TValue>(record: Readonly<Record<string, TValue>>, id: string): Readonly<Record<string, TValue>> =>
  Object.fromEntries(Object.entries(record).filter(([key]) => key !== id));

@Injectable()
export class MailboxesPageService {
  private readonly api = inject(DataSourceAccountsService);
  private readonly slackApi = inject(DataSlackAccountsService);
  private readonly mastodonApi = inject(DataMastodonAccountsService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly awaitingListAfterTest = new Set<string>();
  private readonly pageEnded = signal(false);

  private readonly list = new LoadedResource<readonly SourceAccountSummary[]>(
    () =>
      this.api.list().pipe(
        tap({
          next: (accounts) => this.settleStaleErrors(accounts),
          error: () => this.awaitingListAfterTest.clear(),
        }),
      ),
    [],
    this.destroyRef,
  );

  readonly accounts = this.list.value;
  readonly loading = this.list.loading;
  readonly answered = this.list.answered;
  readonly loadErrorKey = this.list.errorKey;
  readonly activity = signal<Readonly<Record<string, MailboxActivity>>>({});
  private readonly resultsState = signal<Readonly<Record<string, MailboxTestOutcome>>>({});
  private readonly staleErrorIdsState = signal<ReadonlySet<string>>(new Set());
  private readonly keyStoredIdsState = signal<ReadonlySet<string>>(new Set());
  private readonly actionErrorKeyState = signal<string | null>(null);
  private readonly noticeKeyState = signal<string | null>(null);
  readonly results = this.resultsState.asReadonly();
  readonly staleErrorIds = this.staleErrorIdsState.asReadonly();
  readonly keyStoredIds = this.keyStoredIdsState.asReadonly();
  readonly actionErrorKey = this.actionErrorKeyState.asReadonly();
  readonly noticeKey = this.noticeKeyState.asReadonly();
  readonly gone = this.pageEnded.asReadonly();

  constructor() {
    this.destroyRef.onDestroy(() => this.pageEnded.set(true));
  }

  load(): void {
    this.list.load();
  }

  clearActionError(): void {
    this.actionErrorKeyState.set(null);
    this.noticeKeyState.set(null);
  }

  microsoftSignInReady(address: string): Observable<boolean> {
    this.actionErrorKeyState.set(null);
    return this.api.propose({ address: address.trim() }).pipe(
      map((proposal) => proposal.microsoftSignInConfigured),
      tap((ready) => {
        if (!ready) this.actionErrorKeyState.set(SWITCH_NOT_READY_KEY);
      }),
      catchError((error: unknown) => {
        if (statusOf(error) !== HttpStatus.UNAUTHORIZED) this.actionErrorKeyState.set(SWITCH_CHECK_FAILED_KEY);
        return of(false);
      }),
    );
  }

  test(id: string): void {
    this.startTest(id, false);
  }

  testAfterKeyRenewal(id: string): void {
    this.startTest(id, true);
  }

  private startTest(id: string, afterKeyRenewal: boolean): void {
    if (!this.begin(id, 'testing')) return;
    this.runTest(id)
      .pipe(
        tap((outcome) => {
          if (afterKeyRenewal && outcome !== null && !outcome.ok) this.keyStoredIdsState.update((ids) => new Set([...ids, id]));
        }),
        takeUntilDestroyed(this.destroyRef),
        finalize(() => this.end(id)),
      )
      .subscribe();
  }

  remove(id: string): Observable<boolean> {
    return defer(() => {
      if (!this.begin(id, 'deleting')) return EMPTY;
      const linkedDevice = isLinkedDeviceKind(this.kindOf(id));
      const logoutFailedKey = linkedDevice ? LINKED_DEVICE_REMOTE_LOGOUT_FAILED_KEY : REMOTE_LOGOUT_FAILED_KEY;
      return this.api.remove(id).pipe(
        tap((remoteLogout) => {
          this.forget(id);
          const unconfirmed = remoteLogout === 'failed' || (linkedDevice && remoteLogout !== 'done');
          if (unconfirmed) this.noticeKeyState.set(logoutFailedKey);
          this.list.load();
        }),
        map(() => true),
        catchError((error: unknown) => of(this.removeFailed(error))),
        finalize(() => this.end(id)),
      );
    });
  }

  changePassword(id: string, password: string): Observable<MailboxPasswordChange> {
    return defer(() => {
      if (!this.begin(id, 'saving-password')) return EMPTY;
      return this.api.changePassword(id, { password }).pipe(
        switchMap(() => this.runTest(id)),
        map((outcome): MailboxPasswordChange => ({ stored: true, errorKey: null, outcome })),
        catchError((error: unknown) => of(this.passwordRefused(error))),
        finalize(() => this.end(id)),
      );
    });
  }

  changeConnection(id: string, request: ChangeMailboxConnectionRequest): Observable<MailboxConnectionSave> {
    return defer(() => {
      if (!this.begin(id, 'saving-connection')) return EMPTY;
      return this.api.changeConnection(id, request).pipe(
        map((change) => this.connectionTested(id, change)),
        catchError((error: unknown) => of(this.connectionRefused(error))),
        finalize(() => this.end(id)),
      );
    });
  }

  renewSlackToken(id: string, userToken: string): Observable<SlackTokenRenewal> {
    return defer(() => {
      if (!this.begin(id, 'renewing-token')) return EMPTY;
      return this.slackApi.renewToken(id, { userToken }).pipe(
        tap(() => this.list.load()),
        map((): SlackTokenRenewal => ({ stored: true, refusal: null })),
        catchError((error: unknown) => of(this.renewalRefused(error))),
        finalize(() => this.end(id)),
      );
    });
  }

  renewMastodonToken(id: string, key: string): Observable<MastodonTokenRenewal> {
    return defer(() => {
      if (!this.begin(id, 'renewing-token')) return EMPTY;
      return this.mastodonApi.renewToken(id, key).pipe(
        tap(() => this.list.load()),
        map((): MastodonTokenRenewal => ({ stored: true, refusal: null })),
        catchError((error: unknown) => of(this.mastodonRenewalRefused(error))),
        finalize(() => this.end(id)),
      );
    });
  }

  changeProcessingMode(id: string, request: UpdateProcessingModeRequest): Observable<ProcessingModeChange> {
    return defer(() => {
      if (!this.begin(id, 'saving-mode')) return EMPTY;
      return this.api.setProcessingMode(id, request).pipe(
        tap(() => this.list.load()),
        map((): ProcessingModeChange => ({ stored: true, errorKey: null })),
        catchError((error: unknown) => of(this.modeRefused(error))),
        finalize(() => this.end(id)),
      );
    });
  }

  changeAppearance(id: string, change: AccountAppearanceChange): Observable<AccountAppearanceSave> {
    return defer(() => {
      if (!this.begin(id, 'saving-appearance')) return EMPTY;
      const name$ = change.displayName === undefined ? of(undefined) : this.api.rename(id, { displayName: change.displayName });
      const icon$ = change.iconKey === undefined ? of(undefined) : this.api.setIcon(id, { iconKey: change.iconKey });
      return name$.pipe(
        switchMap(() => icon$),
        tap(() => this.list.load()),
        map((): AccountAppearanceSave => ({ stored: true, errorKey: null })),
        catchError((error: unknown) => of(this.appearanceRefused(error))),
        finalize(() => this.end(id)),
      );
    });
  }

  changeStepBackWhenRead(id: string, enabled: boolean): Observable<StepBackChange> {
    return this.changeStepBack(id, () => this.api.setStepBackWhenRead(id, { enabled }));
  }

  changeStepBackWhenAnswered(id: string, enabled: boolean): Observable<StepBackChange> {
    return this.changeStepBack(id, () => this.api.setStepBackWhenAnswered(id, { enabled }));
  }

  changeOpenLinksDeclined(id: string, declined: boolean): Observable<OpenLinksDeclinedChange> {
    return defer(() => {
      if (!this.begin(id, 'saving-open-links-ask')) return EMPTY;
      return this.api.setOpenLinksDeclined(id, { declined }).pipe(
        tap(() => this.list.load()),
        map((): OpenLinksDeclinedChange => ({ stored: true, errorKey: null })),
        catchError((error: unknown) => of(this.openLinksDeclinedRefused(error))),
        finalize(() => this.end(id)),
      );
    });
  }

  private begin(id: string, activity: MailboxActivity): boolean {
    if (this.activity()[id] !== undefined) return false;
    this.activity.update((current) => ({ ...current, [id]: activity }));
    this.actionErrorKeyState.set(null);
    this.noticeKeyState.set(null);
    this.forget(id);
    return true;
  }

  private end(id: string): void {
    this.activity.update((current) => withoutId(current, id));
  }

  private forget(id: string): void {
    this.resultsState.update((current) => withoutId(current, id));
    this.staleErrorIdsState.update((ids) => new Set([...ids].filter((value) => value !== id)));
    this.keyStoredIdsState.update((ids) => new Set([...ids].filter((value) => value !== id)));
  }

  private runTest(id: string): Observable<MailboxTestOutcome | null> {
    const kind = this.kindOf(id);
    return this.api.test(id).pipe(
      map((result) => this.accept(id, toOutcome(result, kind))),
      catchError((error: unknown) => of(this.testFailed(id, statusOf(error)))),
    );
  }

  private kindOf(id: string): SourceKind {
    return this.accounts().find((account) => account.id === id)?.kind ?? MAIL_KIND;
  }

  private accept(id: string, outcome: MailboxTestOutcome): MailboxTestOutcome {
    this.resultsState.update((current) => ({ ...current, [id]: outcome }));
    if (outcome.ok) this.awaitingListAfterTest.add(id);
    this.list.load();
    return outcome;
  }

  private testFailed(id: string, status: number): MailboxTestOutcome | null {
    if (status === HttpStatus.UNAUTHORIZED) return null;
    const outcome = failureOutcome(errorKeyFor(status, TEST_ERROR_KEYS));
    if (status === HttpStatus.NOT_FOUND) {
      this.mailboxGone();
      return outcome;
    }
    this.resultsState.update((current) => ({ ...current, [id]: outcome }));
    return outcome;
  }

  private removeFailed(error: unknown): boolean {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return false;
    if (status === HttpStatus.NOT_FOUND) {
      this.mailboxGone();
      return false;
    }
    this.actionErrorKeyState.set(errorKeyFor(status, DELETE_ERROR_KEYS));
    return false;
  }

  private passwordRefused(error: unknown): MailboxPasswordChange {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return { stored: false, errorKey: null, outcome: null };
    if (RELOAD_AFTER_STATUSES.includes(status)) this.list.load();
    if (status === HttpStatus.NOT_FOUND) this.actionErrorKeyState.set(MAILBOX_GONE_KEY);
    return { stored: false, errorKey: errorKeyFor(status, MAILBOX_PASSWORD_ERROR_KEYS), outcome: null };
  }

  private connectionTested(id: string, change: MailboxConnectionChange): MailboxConnectionSave {
    const outcome = toOutcome(change.test, MAIL_KIND);
    if (change.saved) this.accept(id, outcome);
    return { saved: change.saved, errorKey: null, outcome };
  }

  private connectionRefused(error: unknown): MailboxConnectionSave {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return { saved: false, errorKey: null, outcome: null };
    this.afterRefusedWrite(status);
    return { saved: false, errorKey: errorKeyFor(status, MAILBOX_CONNECTION_ERROR_KEYS), outcome: null };
  }

  private renewalRefused(error: unknown): SlackTokenRenewal {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return { stored: false, refusal: null };
    this.afterRefusedWrite(status);
    return { stored: false, refusal: slackRefusal(error, RENEW_SLACK_ERROR_KEYS) };
  }

  private mastodonRenewalRefused(error: unknown): MastodonTokenRenewal {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return { stored: false, refusal: null };
    this.afterRefusedWrite(status);
    return { stored: false, refusal: mastodonRefusal(error, RENEW_MASTODON_ERROR_KEYS) };
  }

  private modeRefused(error: unknown): ProcessingModeChange {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return { stored: false, errorKey: null };
    this.afterRefusedWrite(status);
    return { stored: false, errorKey: errorKeyFor(status, PROCESSING_MODE_ERROR_KEYS) };
  }

  private appearanceRefused(error: unknown): AccountAppearanceSave {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return { stored: false, errorKey: null };
    this.list.load();
    if (status === HttpStatus.NOT_FOUND) this.actionErrorKeyState.set(MAILBOX_GONE_KEY);
    return { stored: false, errorKey: errorKeyFor(status, ACCOUNT_APPEARANCE_ERROR_KEYS) };
  }

  private changeStepBack(id: string, send: () => Observable<void>): Observable<StepBackChange> {
    return defer(() => {
      if (!this.begin(id, 'saving-step-back')) return EMPTY;
      return send().pipe(
        tap(() => this.list.load()),
        map((): StepBackChange => ({ stored: true, errorKey: null })),
        catchError((error: unknown) => of(this.stepBackRefused(error))),
        finalize(() => this.end(id)),
      );
    });
  }

  private stepBackRefused(error: unknown): StepBackChange {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return { stored: false, errorKey: null };
    this.afterRefusedWrite(status);
    return { stored: false, errorKey: errorKeyFor(status, STEP_BACK_ERROR_KEYS) };
  }

  private openLinksDeclinedRefused(error: unknown): OpenLinksDeclinedChange {
    const status = statusOf(error);
    if (status === HttpStatus.UNAUTHORIZED) return { stored: false, errorKey: null };
    this.afterRefusedWrite(status);
    return { stored: false, errorKey: errorKeyFor(status, OPEN_LINKS_DECLINED_ERROR_KEYS) };
  }

  private afterRefusedWrite(status: number): void {
    if (RELOAD_AFTER_STATUSES.includes(status)) this.list.load();
    if (status === HttpStatus.NOT_FOUND) this.actionErrorKeyState.set(MAILBOX_GONE_KEY);
  }

  private mailboxGone(): void {
    this.actionErrorKeyState.set(MAILBOX_GONE_KEY);
    this.list.load();
  }

  private settleStaleErrors(accounts: readonly SourceAccountSummary[]): void {
    const stale = [...this.awaitingListAfterTest].filter((id) => accounts.some((account) => account.id === id && lastAttemptFailed(account)));
    this.awaitingListAfterTest.clear();
    if (stale.length > 0) this.staleErrorIdsState.update((ids) => new Set([...ids, ...stale]));
  }
}
