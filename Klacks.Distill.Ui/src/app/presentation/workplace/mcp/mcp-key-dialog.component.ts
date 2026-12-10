// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that creates a key for an external AI tool and shows it once. The form asks for the name (1 to 60 characters) and for what
 * the tool sees: placeholders (the default) or real names, addresses and phone numbers, which needs a warning to be read and an
 * explicit confirmation and cannot be changed later. Then one request creates the key; a refusal is said in words and the form
 * stays. The key comes back in the answer only; the dialog holds it in plainKey, shows it as the text of one element with a copy
 * icon (it is copied only when that icon is clicked) and says it is never shown again. plainKey is set to null when the dialog is
 * closed and when it is destroyed (Esc, the end of the page), is never handed to the opener, a service, the storage, the address,
 * a toast or the log, and is in no attribute (the guard mcp-plain-key.guard.spec.ts holds this). The list of keys behind the dialog
 * is reloaded by the page service. Open it with openGuardedDialog, the page's injector and a static backdrop, so a stray click does
 * not lose the key. While the key is being created the dialog cannot be closed.
 * @param label - The typed name of the key
 * @param masking - What the tool sees: Masked (default) or Unmasked
 * @param understood - The confirmation that real data is meant; only counts for Unmasked
 * @param busy - The create request is open
 * @param errorKey - i18n key of the refusal; null when there is none
 * @param plainKey - The key of the created tool, shown once; null before it is created and after the dialog is closed
 * @param copyState - Whether the last copy of the key worked
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { McpSettingsPageService } from '../../../application/mcp/mcp-settings-page.service';
import { MCP_KEY_LABEL_MAX_LENGTH, MCP_KEY_LIFETIME_DAYS, MCP_MAX_ACTIVE_KEYS, McpMaskingValue } from '../../../domain/constants/mcp.constants';
import { McpMasking } from '../../../domain/models/mcp/mcp-masking.type';
import { copyTextToClipboard } from '../../shared/clipboard/copy-text-to-clipboard.helper';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { CopyState } from '../../shared/device-code-dialog/copy-state.type';
import { MCP_ICONS } from './mcp-icons.constants';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';

@Component({
  selector: 'app-mcp-key-dialog',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent],
  templateUrl: './mcp-key-dialog.component.html',
  styleUrl: './mcp-key-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class McpKeyDialogComponent {
  private readonly page = inject(McpSettingsPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private readonly destroyRef = inject(DestroyRef);

  readonly icons = MCP_ICONS;
  readonly labelMaxLength = MCP_KEY_LABEL_MAX_LENGTH;
  readonly maskedValue = McpMaskingValue.MASKED;
  readonly unmaskedValue = McpMaskingValue.UNMASKED;
  readonly labelHintParams = { max: MCP_KEY_LABEL_MAX_LENGTH };
  readonly errorParams = { max: MCP_KEY_LABEL_MAX_LENGTH, keys: MCP_MAX_ACTIVE_KEYS };
  readonly lifetimeParams = { days: MCP_KEY_LIFETIME_DAYS, max: MCP_MAX_ACTIVE_KEYS };

  readonly label = signal('');
  readonly masking = signal<McpMasking>(McpMaskingValue.MASKED);
  readonly understood = signal(false);
  readonly busy = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly plainKey = signal<string | null>(null);
  readonly copyState = signal<CopyState>('idle');

  readonly unmasked = computed(() => this.masking() === McpMaskingValue.UNMASKED);
  readonly canCreate = computed(() => {
    const length = this.label().trim().length;
    const confirmed = !this.unmasked() || this.understood();
    return !this.busy() && length > 0 && length <= MCP_KEY_LABEL_MAX_LENGTH && confirmed;
  });

  constructor() {
    this.destroyRef.onDestroy(() => this.plainKey.set(null));
  }

  setLabel(value: string): void {
    this.label.set(value);
    this.errorKey.set(null);
  }

  setMasking(value: McpMasking): void {
    this.masking.set(value);
    this.understood.set(false);
  }

  setUnderstood(value: boolean): void {
    this.understood.set(value);
  }

  submit(event: Event): void {
    event.preventDefault();
    if (!this.canCreate()) return;
    this.busy.set(true);
    this.errorKey.set(null);
    this.page
      .createKey({ label: this.label().trim(), masking: this.masking() })
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.created === null) {
          this.errorKey.set(result.errorKey);
          return;
        }
        this.plainKey.set(result.created.plainKey);
      });
  }

  copyKey(): void {
    this.copyState.set('idle');
    void copyTextToClipboard(this.plainKey()).then((copied) => this.copyState.set(copied ? 'copied' : 'failed'));
  }

  close(): void {
    this.plainKey.set(null);
    this.copyState.set('idle');
    this.activeModal.dismiss();
  }
}
