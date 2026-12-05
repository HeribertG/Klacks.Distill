// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "External AI tools (MCP)" of the settings page: what the access is and what a tool sees, the main switch (off by default;
 * saved at once, taken back when the API refuses; disabled when the installation's configuration forbids the access or the
 * installation runs in the internet mode, each with its note), the list of
 * keys (name, the last four characters, what the key sees with a warning icon for real data, created, last used, expires, calls in
 * 30 days, and an icon to revoke an active key after a question), the icon that opens the dialog creating a key, and the
 * instructions to connect a tool. The key itself is never in the list; only the dialog that creates it shows it, once. The card
 * provides the page service, so the data ends with it, and the dialog shares it through the card's injector.
 * @param busy - A save of the switch is running
 * @param busyKeyId - The key whose revoke is being asked or sent; null when none
 * @param errorKey - i18n key of the refusal of the last action; null when there is none
 * @param addTone - The plus is marked (attention) while the key list is answered and empty, so creating a key is the next step
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, Injector, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { McpSettingsPageService } from '../../../application/mcp/mcp-settings-page.service';
import { LanguageService } from '../../../application/preferences/language.service';
import { WriteResult } from '../../../application/shared/write-result.interface';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import { McpErrorKeys } from '../../../domain/constants/mcp-error-keys.constants';
import { McpKeyStateValue, McpMaskingValue } from '../../../domain/constants/mcp.constants';
import { formatShortTimestamp } from '../../../domain/helpers/date-format.helper';
import { McpKeySummary } from '../../../domain/models/mcp/mcp-key-summary.interface';
import { CONFIRM_DIALOG_TITLE_ID } from '../../shared/confirm-dialog/confirm-dialog-title.constants';
import { ConfirmDialogComponent } from '../../shared/confirm-dialog/confirm-dialog.component';
import { openGuardedDialog } from '../../shared/dialog/open-guarded-dialog.helper';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { IconCommandTone } from '../../shared/icon-command/icon-command-tone.type';
import { ToastService } from '../../toast/toast.service';
import { McpConnectInstructionsComponent } from './mcp-connect-instructions.component';
import { MCP_ICONS } from './mcp-icons.constants';
import { McpKeyDialogComponent } from './mcp-key-dialog.component';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';

const KEY_DIALOG_TITLE_ID = 'mcp-key-title';
const REVOKE_TITLE_KEY = 'mcp.revoke.title';
const REVOKE_MESSAGE_KEY = 'mcp.revoke.message';
const REVOKE_CONFIRM_KEY = 'mcp.revoke.confirm';
const REVOKED_KEY = 'mcp.revoke.done';

@Component({
  selector: 'app-mcp-settings-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, McpConnectInstructionsComponent, ExplanationComponent],
  providers: [McpSettingsPageService],
  templateUrl: './mcp-settings-card.component.html',
  styleUrl: './mcp-settings-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class McpSettingsCardComponent implements OnInit {
  protected readonly page = inject(McpSettingsPageService);
  private readonly modal = inject(NgbModal);
  private readonly injector = inject(Injector);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly language = inject(LanguageService).language;

  protected readonly icons = MCP_ICONS;
  protected readonly addTone = computed<IconCommandTone>(() =>
    this.page.keysAnswered() && this.page.keys().length === 0 && this.page.keysErrorKey() === null ? 'attention' : 'default',
  );
  protected readonly forbiddenKey = McpErrorKeys.DISABLED_BY_CONFIGURATION;
  protected readonly internetModeKey = McpErrorKeys.INTERNET_MODE;
  protected readonly unmaskedValue = McpMaskingValue.UNMASKED;
  protected readonly activeState = McpKeyStateValue.ACTIVE;
  protected readonly expiredState = McpKeyStateValue.EXPIRED;

  protected readonly busy = signal(false);
  protected readonly busyKeyId = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);

  ngOnInit(): void {
    this.page.load();
  }

  protected time(value: string | null): string {
    return formatShortTimestamp(value, this.language(), Date.now());
  }

  protected onSwitch(input: HTMLInputElement): void {
    const stored = this.page.settings();
    if (stored === null || this.busy()) {
      input.checked = stored?.enabled ?? input.checked;
      return;
    }
    this.busy.set(true);
    this.errorKey.set(null);
    this.watch(this.page.setEnabled(input.checked), () => (input.checked = stored.enabled), () => this.toast.showSuccess(this.translate.instant(COMMON_SAVED_KEY)));
  }

  protected newKey(): void {
    this.errorKey.set(null);
    openGuardedDialog(this.modal, McpKeyDialogComponent, { injector: this.injector, titleId: KEY_DIALOG_TITLE_ID, staticBackdrop: true });
  }

  protected revoke(key: McpKeySummary): void {
    if (this.busyKeyId() !== null) return;
    this.busyKeyId.set(key.id);
    this.errorKey.set(null);
    const dialog = openGuardedDialog(this.modal, ConfirmDialogComponent, {
      injector: this.injector,
      titleId: CONFIRM_DIALOG_TITLE_ID,
      configure: (confirm) =>
        confirm.configure({
          titleKey: REVOKE_TITLE_KEY,
          message: this.translate.instant(REVOKE_MESSAGE_KEY, { label: key.label }),
          confirmKey: REVOKE_CONFIRM_KEY,
        }),
    });
    dialog.result.then(
      () => this.send(key),
      () => this.busyKeyId.set(null),
    );
  }

  private send(key: McpKeySummary): void {
    this.page
      .revokeKey(key.id)
      .pipe(
        finalize(() => this.busyKeyId.set(null)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => this.accept(result, () => this.toast.showSuccess(this.translate.instant(REVOKED_KEY))));
  }

  private watch(save: Observable<WriteResult>, onRefused: () => void, onSaved: () => void): void {
    save
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => this.accept(result, onSaved, onRefused));
  }

  private accept(result: WriteResult, onSaved: () => void, onRefused: () => void = () => undefined): void {
    if (result.sessionEnded) return;
    if (result.errorKey !== null) {
      this.errorKey.set(result.errorKey);
      onRefused();
      return;
    }
    onSaved();
  }
}
