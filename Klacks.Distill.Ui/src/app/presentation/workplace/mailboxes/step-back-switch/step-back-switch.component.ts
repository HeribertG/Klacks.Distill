// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The switch of a mail account that says whether its notes step back once the mail was read in the mailbox, with what Distill
 * looks at and what it never does in a collapsed explanation (a long text, owner rule of 2026-12-04). A change is stored at once
 * through the page service of the card "Konten" and counts as the one action of the account; while another action runs on it the
 * switch is locked. A refused change puts the switch back and says why under it (nothing for a 401, and nothing when the
 * recovery-way toast already said it).
 * @param account - The account as the list showed it last
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { SourceAccountSummary } from '../../../../domain/models/mailboxes/source-account-summary.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const SWITCH_PREFIX = 'step-back-';
const HINT_SUFFIX = '-hint';
const ERROR_SUFFIX = '-error';

@Component({
  selector: 'app-step-back-switch',
  imports: [TranslateModule, ExplanationComponent],
  templateUrl: './step-back-switch.component.html',
  styleUrl: './step-back-switch.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class StepBackSwitchComponent {
  private readonly page = inject(MailboxesPageService);
  private readonly destroyRef = inject(DestroyRef);

  readonly account = input.required<SourceAccountSummary>();

  protected readonly errorKey = signal<string | null>(null);
  protected readonly switchId = computed(() => SWITCH_PREFIX + this.account().id);
  protected readonly hintId = computed(() => this.switchId() + HINT_SUFFIX);
  protected readonly errorId = computed(() => this.switchId() + ERROR_SUFFIX);
  protected readonly describedBy = computed(() => (this.errorKey() ? `${this.hintId()} ${this.errorId()}` : this.hintId()));
  protected readonly enabled = computed(() => this.account().stepBackWhenRead !== false);
  protected readonly busy = computed(() => this.page.activity()[this.account().id] !== undefined);

  protected change(toggle: HTMLInputElement): void {
    const wanted = toggle.checked;
    this.errorKey.set(null);
    this.page
      .changeStepBackWhenRead(this.account().id, wanted)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((result) => {
        if (result.stored) return;
        toggle.checked = !wanted;
        this.errorKey.set(result.errorKey ? result.errorKey : null);
      });
  }
}
