// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The one shared state of the announced changes of the signed-in session (F47): the banner of the shell and the tile of the profile
 * page read the same signals, so a cancel in one of them empties both. reload reads the list (a newer read replaces an older one; a
 * failed read keeps the last good state and sets loadFailed); cancelAll sends the cancel of an unrestricted session (the API asks for a
 * fresh sign-in, the step-up dialog of the interceptor answers that) and reads the list again on success; clear drops the state at the
 * sign-out and drops a read still on its way, so the next session starts clean.
 * @param state - The last good answer; null before the first one
 * @param loadFailed - True when the last read failed
 * @param changes - The changes that wait, an empty list while nothing is known
 * @param restricted - True when this session was signed in with a recovery code
 * @param cancelledAtSignIn - What the sign-in of this session cancelled, until the owner confirms it with acknowledgeNotice
 */
import { computed, DestroyRef, inject, Injectable, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { EMPTY, Observable, Subject, switchMap, tap } from 'rxjs';
import { PendingSecurityChange } from '../../domain/models/session/pending-security-change.interface';
import { PendingSecurityChanges } from '../../domain/models/session/pending-security-changes.interface';
import { SignInCancelNotice } from '../../domain/models/session/sign-in-cancel-notice.interface';
import { LoadAnswer } from '../shared/load-answer.type';
import { toLoadAnswer } from '../shared/load-answer.helper';
import { PendingChangesService } from './pending-changes.service';

const NO_CHANGES: readonly PendingSecurityChange[] = [];
const NO_NOTICES: readonly SignInCancelNotice[] = [];

@Injectable({ providedIn: 'root' })
export class PendingChangesStateService {
  private readonly api = inject(PendingChangesService);
  private readonly reads = new Subject<boolean>();
  private readonly stateSignal = signal<PendingSecurityChanges | null>(null);
  private readonly loadFailedSignal = signal(false);

  readonly state = this.stateSignal.asReadonly();
  readonly loadFailed = this.loadFailedSignal.asReadonly();
  readonly changes = computed(() => this.stateSignal()?.changes ?? NO_CHANGES);
  readonly restricted = computed(() => this.stateSignal()?.recoveryRestricted ?? false);
  readonly cancelledAtSignIn = computed(() => this.stateSignal()?.cancelledAtSignIn ?? NO_NOTICES);

  constructor() {
    this.reads
      .pipe(
        switchMap((load) => (load ? toLoadAnswer(this.api.list()) : EMPTY)),
        takeUntilDestroyed(inject(DestroyRef)),
      )
      .subscribe((answer) => this.accept(answer));
  }

  reload(): void {
    this.reads.next(true);
  }

  cancelAll(): Observable<void> {
    return this.api.cancel().pipe(tap(() => this.reload()));
  }

  acknowledgeNotice(): Observable<void> {
    return this.api.acknowledgeNotice().pipe(tap(() => this.reload()));
  }

  clear(): void {
    this.reads.next(false);
    this.stateSignal.set(null);
    this.loadFailedSignal.set(false);
  }

  private accept(answer: LoadAnswer<PendingSecurityChanges>): void {
    this.loadFailedSignal.set(!answer.ok);
    if (answer.ok) this.stateSignal.set(answer.value);
  }
}
