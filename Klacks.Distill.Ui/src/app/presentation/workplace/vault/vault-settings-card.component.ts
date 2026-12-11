// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Channel vault" of the settings page: what the vault is (and that a forgotten vault password loses it), how to install the
 * browser extension, an icon that downloads the packed extension of this installation as a zip (saved through a temporary object
 * address that is revoked at once; a missing package is said in the error line), the status (set up or not, how many logins are stored, in the singular or plural form of the UI language, see pluralKey), the icon that creates a one-time pairing code, the
 * list of paired browsers with an icon to disconnect an active one after a question, and an icon that deletes the vault after a
 * question. The pairing code lives only in one signal of this card, as the text of one element beside the address of Distill and the
 * time it stops working; it is set to null when that time passes, when a newer code replaces it, when a browser paired with it and
 * when the card is destroyed, and it is never stored, toasted, logged or put into an address. Code and address each have a copy
 * icon: a click puts that text on the clipboard (only then, by the owner's click) and the icon shows a check mark for a moment; a
 * refused clipboard says so in the error line. While a code is shown the card reads the overview again every few seconds (quietly,
 * without an error flash); a browser that is active now and was not when the code was shown counts as paired: the code goes away
 * and a toast names the browser. The overview is also read again quietly when the window gets the focus back or the page becomes
 * visible, so logins stored in the extension show without a reload. The card provides the page service, so the data ends with it.
 * @param busy - A pairing code or a deletion is being asked for or sent
 * @param busyDeviceId - The browser whose disconnect is being asked or sent; null when none
 * @param errorKey - i18n key of the refusal of the last action; null when there is none
 * @param pairing - The code on show; null when there is none
 * @param expiryTimer - The timer that takes the code away when it stops working
 * @param copied - The text whose copy icon shows the check mark; null when none
 * @param activeBeforeCode - The ids of the browsers that were active when the code was shown; null until the overview is known
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, effect, inject, Injector, OnInit, signal, untracked } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { filter, finalize, fromEvent, merge, Subscription } from 'rxjs';
import { WAIT } from '../../../application/polling/wait.token';
import { VAULT_PAIRING_POLL_INTERVAL_MS } from '../../../domain/constants/polling.constants';
import { activeVaultDeviceIds, newlyPairedVaultDevice } from '../../../domain/helpers/vault-devices.helper';
import { VaultOverview } from '../../../domain/models/vault/vault-overview.interface';
import { copyTextToClipboard } from '../../shared/clipboard/copy-text-to-clipboard.helper';
import { VaultCopyTarget } from './vault-copy-target.type';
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
import { VAULT_READY_KEYS } from './vault-status-keys.constants';
import { pluralKey } from '../../../domain/helpers/plural-key.helper';
import { ExplainButtonComponent } from '../../shared/explain-button/explain-button.component';

const REVOKE_TITLE_KEY = 'vault.revoke.title';
const REVOKE_MESSAGE_KEY = 'vault.revoke.message';
const REVOKE_CONFIRM_KEY = 'vault.revoke.confirm';
const REVOKED_KEY = 'vault.revoke.done';
const DELETE_TITLE_KEY = 'vault.delete.title';
const DELETE_MESSAGE_KEY = 'vault.delete.message';
const DELETE_CONFIRM_KEY = 'vault.delete.confirm';
const DELETED_KEY = 'vault.delete.done';
const PAIRED_KEY = 'vault.pairing.paired';
const COPY_FAILED_KEY = 'vault.pairing.copy-failed';
const COPIED_MARK_MS = 2000;
const HIDDEN = 'hidden';

@Component({
  selector: 'app-vault-settings-card',
  imports: [ExplainButtonComponent, TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent],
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

  protected readonly readyKey = computed(() => pluralKey(VAULT_READY_KEYS, this.page.overview()?.entryCount ?? 0, this.language()));
  protected readonly busy = signal(false);
  protected readonly busyDeviceId = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly pairing = signal<VaultPairingCode | null>(null);
  protected readonly copied = signal<VaultCopyTarget | null>(null);
  private readonly wait = inject(WAIT);
  private expiryTimer: ReturnType<typeof setTimeout> | null = null;
  private copiedMark: Subscription | null = null;
  private poll: Subscription | null = null;
  private activeBeforeCode: ReadonlySet<string> | null = null;
  private destroyed = false;

  constructor() {
    this.destroyRef.onDestroy(() => {
      this.destroyed = true;
      this.clearPairing();
      this.clearCopied();
    });
    effect(() => {
      const overview = this.page.overview();
      if (overview !== null) untracked(() => this.watchPairing(overview));
    });
    const view = this.document.defaultView;
    if (view !== null) {
      merge(fromEvent(view, 'focus'), fromEvent(this.document, 'visibilitychange'))
        .pipe(
          filter(() => this.document.visibilityState !== HIDDEN),
          takeUntilDestroyed(this.destroyRef),
        )
        .subscribe(() => this.page.refresh());
    }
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

  protected copy(target: VaultCopyTarget, text: string): void {
    this.errorKey.set(null);
    void copyTextToClipboard(text).then((done) => {
      if (this.destroyed) return;
      this.clearCopied();
      if (!done) {
        this.errorKey.set(COPY_FAILED_KEY);
        return;
      }
      this.copied.set(target);
      this.copiedMark = this.wait(COPIED_MARK_MS).subscribe(() => this.clearCopied());
    });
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
    const overview = this.page.overview();
    this.activeBeforeCode = overview === null ? null : activeVaultDeviceIds(overview);
    this.pairing.set(code);
    this.expiryTimer = setTimeout(() => this.clearPairing(), remainingMs);
    this.schedulePoll();
  }

  private schedulePoll(): void {
    this.poll = this.wait(VAULT_PAIRING_POLL_INTERVAL_MS).subscribe(() => {
      if (this.pairing() === null) return;
      if (this.document.visibilityState !== HIDDEN) this.page.refresh();
      this.schedulePoll();
    });
  }

  private watchPairing(overview: VaultOverview): void {
    if (this.pairing() === null) return;
    if (this.activeBeforeCode === null) {
      this.activeBeforeCode = activeVaultDeviceIds(overview);
      return;
    }
    const paired = newlyPairedVaultDevice(overview, this.activeBeforeCode);
    if (paired === null) return;
    this.clearPairing();
    this.toast.showSuccess(this.translate.instant(PAIRED_KEY, { name: paired.name }));
  }

  private clearPairing(): void {
    if (this.expiryTimer !== null) clearTimeout(this.expiryTimer);
    this.expiryTimer = null;
    this.poll?.unsubscribe();
    this.poll = null;
    this.activeBeforeCode = null;
    this.pairing.set(null);
    if (this.copied() === 'code') this.clearCopied();
  }

  private clearCopied(): void {
    this.copiedMark?.unsubscribe();
    this.copiedMark = null;
    this.copied.set(null);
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
