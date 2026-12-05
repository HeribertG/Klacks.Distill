// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Shows the recovery codes the API answered this once, with a copy and a download button and the confirmation that they are kept
 * somewhere safe. The codes live only as long as this component: they are never logged, stored in the browser or put into an
 * address; the download is a text file made in the page.
 * @param codes - The recovery codes, in their display form
 * @param saved - Two-way bound: true once the owner confirmed that the codes are kept
 */
import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, input, model, signal } from '@angular/core';
import { TranslateModule } from '@ngx-translate/core';
import { RECOVERY_CODES_FILE_NAME } from '../../../domain/constants/second-factor.constants';
import { copyTextToClipboard } from '../clipboard/copy-text-to-clipboard.helper';

const LINE_BREAK = '\n';
const TEXT_TYPE = 'text/plain;charset=utf-8';

@Component({
  selector: 'app-recovery-codes-list',
  imports: [TranslateModule],
  templateUrl: './recovery-codes-list.component.html',
  styleUrl: './recovery-codes-list.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class RecoveryCodesListComponent {
  private readonly document = inject(DOCUMENT);

  readonly codes = input.required<readonly string[]>();
  readonly saved = model(false);
  protected readonly copied = signal<boolean | null>(null);

  protected copy(): void {
    void copyTextToClipboard(this.text()).then((copied) => this.copied.set(copied));
  }

  protected download(): void {
    const url = URL.createObjectURL(new Blob([this.text()], { type: TEXT_TYPE }));
    const link = this.document.createElement('a');
    link.href = url;
    link.download = RECOVERY_CODES_FILE_NAME;
    link.click();
    URL.revokeObjectURL(url);
  }

  private text(): string {
    return this.codes().join(LINE_BREAK) + LINE_BREAK;
  }
}