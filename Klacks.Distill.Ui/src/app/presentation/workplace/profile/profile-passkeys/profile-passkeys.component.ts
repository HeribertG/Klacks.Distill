// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Tile "Passkeys" of the profile page (internet mode only): a plain explanation of what a passkey is and what the browser shows next,
 * the owner's passkeys with name, creation and last use, adding one with a
 * name (fresh sign-in; the browser asks for the fingerprint, face or device PIN), renaming one in place, removing one after a
 * confirmation (the last one with a warning; refused for an owner without the authenticator app; the API then ends every other session) and lifting every lock of the sign-in brake (only
 * after a passkey confirmed this session; the step-up dialog asks for it on the way). The list is read again after every change.
 * @param passkeys - The passkeys as the API listed them; null before the first answer
 * @param editingId - The passkey whose name is being changed; null when none is
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, Injector, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { LanguageService } from '../../../../application/preferences/language.service';
import { PasskeyService } from '../../../../application/session/passkey.service';
import { passkeyErrorKey } from '../../../../application/session/passkey-error.helper';
import {
  LOCKS_LIFT_ERROR_KEYS,
  PASSKEY_CHANGE_ERROR_KEYS,
  PASSKEY_REMOVE_ERROR_KEYS,
  PASSKEYS_LOAD_ERROR_KEY,
} from '../../../../application/session/session-error-keys.constants';
import { PASSKEY_LABEL_MAX_LENGTH } from '../../../../domain/constants/passkey.constants';
import { formatTimestamp } from '../../../../domain/helpers/date-format.helper';
import { passkeyLabelOf } from '../../../../domain/helpers/passkey-label.helper';
import { Passkey } from '../../../../domain/models/session/passkey.interface';
import { ConfirmDialogComponent } from '../../../shared/confirm-dialog/confirm-dialog.component';
import { CONFIRM_DIALOG_TITLE_ID } from '../../../shared/confirm-dialog/confirm-dialog-title.constants';
import { openGuardedDialog } from '../../../shared/dialog/open-guarded-dialog.helper';
import { ToastService } from '../../../toast/toast.service';
import { RecoveryWayHandledError } from '../../../../domain/errors/recovery-way-handled.error';
import { ExplainButtonComponent } from '../../../shared/explain-button/explain-button.component';

const REMOVE_KEY = 'profile.passkeys.remove';
const REMOVE_QUESTION_KEY = 'profile.passkeys.remove-question';
const REMOVE_LAST_QUESTION_KEY = 'profile.passkeys.remove-last-question';
const LIFT_KEY = 'profile.passkeys.lift';
const LIFT_QUESTION_KEY = 'profile.passkeys.lift-question';
const ADDED_KEY = 'profile.passkeys.added';
const LIFTED_KEY = 'profile.passkeys.lifted';
const LABEL_MISSING_KEY = 'passkey.error.label';

@Component({
  selector: 'app-profile-passkeys',
  imports: [ExplainButtonComponent, TranslateModule],
  templateUrl: './profile-passkeys.component.html',
  styleUrl: './profile-passkeys.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProfilePasskeysComponent implements OnInit {
  private readonly service = inject(PasskeyService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly language = inject(LanguageService).language;

  protected readonly labelMaxLength = PASSKEY_LABEL_MAX_LENGTH;
  protected readonly supported = this.service.supported();
  protected readonly passkeys = signal<readonly Passkey[] | null>(null);
  protected readonly newLabel = signal('');
  protected readonly editingId = signal<string | null>(null);
  protected readonly editLabel = signal('');
  protected readonly busy = signal(false);
  protected readonly errorKey = signal<string | null>(null);

  ngOnInit(): void {
    this.load();
  }

  protected time(value: string | null): string {
    return formatTimestamp(value, this.language());
  }

  protected add(event: Event): void {
    event.preventDefault();
    const label = passkeyLabelOf(this.newLabel());
    if (this.busy()) return;
    if (label === null) {
      this.errorKey.set(LABEL_MISSING_KEY);
      return;
    }
    this.run(this.service.add(label), () => {
      this.newLabel.set('');
      this.toast.showSuccess(this.translate.instant(ADDED_KEY));
    });
  }

  protected startRename(passkey: Passkey): void {
    this.editingId.set(passkey.id);
    this.editLabel.set(passkey.label);
    this.errorKey.set(null);
  }

  protected cancelRename(): void {
    this.editingId.set(null);
  }

  protected saveRename(event: Event, passkey: Passkey): void {
    event.preventDefault();
    const label = passkeyLabelOf(this.editLabel());
    if (this.busy()) return;
    if (label === null) {
      this.errorKey.set(LABEL_MISSING_KEY);
      return;
    }
    this.run(this.service.rename(passkey.id, label), () => this.editingId.set(null));
  }

  protected remove(passkey: Passkey): void {
    const last = (this.passkeys()?.length ?? 0) <= 1;
    this.confirmThen(REMOVE_KEY, this.translate.instant(last ? REMOVE_LAST_QUESTION_KEY : REMOVE_QUESTION_KEY, { label: passkey.label }), () =>
      this.run(this.service.remove(passkey.id), undefined, PASSKEY_REMOVE_ERROR_KEYS),
    );
  }

  protected liftLocks(): void {
    this.confirmThen(LIFT_KEY, this.translate.instant(LIFT_QUESTION_KEY), () =>
      this.run(this.service.liftLocks(), () => this.toast.showSuccess(this.translate.instant(LIFTED_KEY)), LOCKS_LIFT_ERROR_KEYS),
    );
  }

  private confirmThen(titleKey: string, message: string, action: () => void): void {
    if (this.busy()) return;
    openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) => confirm.configure({ titleKey, message, confirmKey: titleKey }),
    }).result.then(action, () => undefined);
  }

  private run(request: Observable<unknown>, done?: () => void, keys = PASSKEY_CHANGE_ERROR_KEYS): void {
    this.busy.set(true);
    this.errorKey.set(null);
    request
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe({
        next: () => {
          done?.();
          this.load();
        },
        error: (error: unknown) => {
          if (!(error instanceof RecoveryWayHandledError)) this.errorKey.set(passkeyErrorKey(error, keys));
        },
      });
  }

  private load(): void {
    this.service
      .list()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (passkeys) => this.passkeys.set(passkeys),
        error: () => this.errorKey.set(PASSKEYS_LOAD_ERROR_KEY),
      });
  }
}
