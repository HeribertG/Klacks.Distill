// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Channel vault" of the settings page: what the vault is (and that a forgotten vault password loses it), how to install the
 * browser extension, an icon that downloads the packed extension of this installation as a zip (saved through a temporary object
 * address that is revoked at once; a missing package is said in the error line), the status (set up or not, how many logins are stored), the icon that creates a one-time pairing code, the
 * list of paired browsers with an icon to disconnect an active one after a question, and an icon that deletes the vault after a
 * question. The pairing code lives only in one signal of this card, as the text of one element beside the address of Distill and the
 * time it stops working; it is set to null when that time passes, when a newer code replaces it and when the card is destroyed, and
 * it is never stored, toasted, logged or put into an address. The card provides the page service, so the data ends with it.
 * @param busy - A pairing code or a deletion is being asked for or sent
 * @param busyDeviceId - The browser whose disconnect is being asked or sent; null when none
 * @param errorKey - i18n key of the refusal of the last action; null when there is none
 * @param pairing - The code on show; null when there is none
 * @param expiryTimer - The timer that takes the code away when it stops working
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, Injector, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { LanguageService } from '../../../application/preferences/language.service';
import { WriteResult } from '../../../application/shared/write-result.interface';
import { VaultSettingsPageService } from '../../../application/vault/vault-settings-page.service';
import { VAULT_EXTENSION_FILE_NAME } from '../../../domain/constants/vault.constants';
import { formatShortTimestamp, formatTime, parseTimestamp } from '../../../domain/helpers/date-format.helper';
import { VaultDeviceSummary } from '../../../domain/models/vault/vault-device-summary.interface';
import { VaultPairingCode } from '../../../domain/models/vault/vault-pairing-code.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { IconCommandTone } from '../../shared/icon-command/icon-command-tone.type';
import { ToastService } from '../../toast/toast.service';
import { VAULT_ICONS } from './vault-icons.constants';

const REVOKE_TITLE_KEY = 'vault.revoke.title';
const REVOKE_MESSAGE_KEY = 'vault.revoke.message';
const REVOKE_CONFIRM_KEY = 'vault.revoke.confirm';
const REVOKED_KEY = 'vault.revoke.done';
const DELETE_TITLE_KEY = 'vault.delete.title';
const DELETE_MESSAGE_KEY = 'vault.delete.message';
const DELETE_CONFIRM_KEY = 'vault.delete.confirm';
const DELETED_KEY = 'vault.delete.done';

@Component({
  selector: 'app-vault-settings-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent],
  providers: [VaultSettingsPageService],
  templateUrl: './vault-settings-card.component.html',
  styleUrl: './vault-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class VaultSettingsCardComponent implements OnInit {
  protected readonly page = inject(VaultSettingsPageService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly language = inject(LanguageService).language;

  protected readonly icons = VAULT_ICONS;
  private readonly document = inject(DOCUMENT);
  protected readonly address = this.document.location.origin;
  protected readonly pairTone = computed<IconCommandTone>(() =>
    this.page.answered() && this.page.overview()?.devices.every((device) => device.revokedUtc !== null) === true ? 'attention' : 'default',
  );

  protected readonly busy = signal(false);
  protected readonly busyDeviceId = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly pairing = signal<VaultPairingCode | null>(null);
  private expiryTimer: ReturnType<typeof setTimeout> | null = null;

  constructor() {
    this.destroyRef.onDestroy(() => this.clearPairing());
  }

  ngOnInit(): void {
    this.page.load();
  }

  protected time(value: string | null): string {
    return formatShortTimestamp(value, this.language(), Date.now());
  }

  protected expiresAt(code: VaultPairingCode): string {
    return formatTime(code.expiresUtc, this.language());
  }

  protected downloadExtension(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .downloadExtension()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.file === null) {
          this.errorKey.set(result.errorKey);
          return;
        }
        this.save(result.file);
      });
  }

  protected createCode(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .createPairingCode()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.errorKey !== null) {
          this.errorKey.set(result.errorKey);
          return;
        }
        if (result.code !== null) this.showCode(result.code);
      });
  }

  protected revoke(device: VaultDeviceSummary): void {
    if (this.busyDeviceId() !== null) return;
    this.busyDeviceId.set(device.id);
    this.errorKey.set(null);
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: REVOKE_TITLE_KEY,
          message: this.translate.instant(REVOKE_MESSAGE_KEY, { name: device.name }),
          confirmKey: REVOKE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => this.sendRevoke(device),
      () => this.busyDeviceId.set(null),
    );
  }

  protected deleteVault(): void {
    if (this.busy()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: DELETE_TITLE_KEY,
          message: this.translate.instant(DELETE_MESSAGE_KEY),
          confirmKey: DELETE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => this.sendDelete(),
      () => this.busy.set(false),
    );
  }

  private save(file: Blob): void {
    const url = URL.createObjectURL(file);
    const link = this.document.createElement('a');
    link.href = url;
    link.download = VAULT_EXTENSION_FILE_NAME;
    link.click();
    URL.revokeObjectURL(url);
  }

  private showCode(code: VaultPairingCode): void {
    this.clearPairing();
    const expires = parseTimestamp(code.expiresUtc);
    const remainingMs = expires === null ? 0 : expires.getTime() - Date.now();
    if (remainingMs <= 0) return;
    this.pairing.set(code);
    this.expiryTimer = setTimeout(() => this.clearPairing(), remainingMs);
  }

  private clearPairing(): void {
    if (this.expiryTimer !== null) clearTimeout(this.expiryTimer);
    this.expiryTimer = null;
    this.pairing.set(null);
  }

  private sendRevoke(device: VaultDeviceSummary): void {
    this.page
      .revokeDevice(device.id)
      .pipe(
        finalize(() => this.busyDeviceId.set(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => this.accept(result, () => this.toast.showSuccess(this.translate.instant(REVOKED_KEY))));
  }

  private sendDelete(): void {
    this.page
      .deleteVault()
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => this.accept(result, () => this.toast.showSuccess(this.translate.instant(DELETED_KEY))));
  }

  private accept(result: WriteResult, onSaved: () => void): void {
    if (result.sessionEnded) return;
    if (result.errorKey !== null) {
      this.errorKey.set(result.errorKey);
      return;
    }
    onSaved();
  }
}
