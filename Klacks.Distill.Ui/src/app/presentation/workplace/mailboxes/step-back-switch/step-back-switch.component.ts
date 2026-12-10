// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * One of the two switches of a mail, Telegram or Slack account: whether its notes step back once the message was read in its source
 * (kind 'read'), or once the owner answered it there (kind 'answered', owner decisions of 2026-12-10), with what Distill looks at and
 * what it never does in a collapsed explanation (a long text, owner rule of 2026-12-04), worded for the account's kind (mail, Telegram
 * or Slack). A change is stored at once
 * through the page service of the card "Konten" and counts as the one action of the account; while another action runs on it the
 * switch is locked. A refused change puts the switch back and says why under it (nothing for a 401, and nothing when the
 * recovery-way toast already said it); a change refused before it is sent, because another action already runs on the account,
 * puts it back without a text. The shown state follows every new list entry of the account, also one with the old value.
 * The switch renders nothing for an account whose kind is not asked for the read state (every chat kind but Telegram and Slack).
 * @param account - The account as the list showed it last
 * @param kind - Which of the two switches this is: 'read' (default) or 'answered'
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, linkedSignal, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { SourceAccountSummary } from '../../../../domain/models/mailboxes/source-account-summary.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';
import { asksReadState } from '../../../../domain/helpers/read-state-kind.helper';
import { STEP_BACK_SWITCH_TEXTS } from './step-back-switch-texts.constants';
import { StepBackSwitchKind } from './step-back-switch-kind.type';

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
  readonly kind = input<StepBackSwitchKind>('read');

  protected readonly shown = computed(() => asksReadState(this.account().kind));
  protected readonly texts = computed(() => STEP_BACK_SWITCH_TEXTS[this.kind()]);
  protected readonly hintKey = computed(() => this.texts().hintKeyByKind[this.account().kind] ?? this.texts().hintKey);
  protected readonly errorKey = signal<string | null>(null);
  protected readonly switchId = computed(() => this.texts().idPrefix + this.account().id);
  protected readonly hintId = computed(() => this.switchId() + HINT_SUFFIX);
  protected readonly errorId = computed(() => this.switchId() + ERROR_SUFFIX);
  protected readonly describedBy = computed(() => (this.errorKey() ? `${this.hintId()} ${this.errorId()}` : this.hintId()));
  protected readonly enabled = linkedSignal({
    source: () => ({ account: this.account(), kind: this.kind() }),
    computation: ({ account, kind }) => (kind === 'answered' ? account.stepBackWhenAnswered : account.stepBackWhenRead) !== false,
  });
  protected readonly busy = computed(() => this.page.activity()[this.account().id] !== undefined);

  protected change(toggle: HTMLInputElement): void {
    const wanted = toggle.checked;
    let answered = false;
    this.enabled.set(wanted);
    this.errorKey.set(null);
    const id = this.account().id;
    const change = this.kind() === 'answered' ? this.page.changeStepBackWhenAnswered(id, wanted) : this.page.changeStepBackWhenRead(id, wanted);
    change
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (result) => {
          answered = true;
          if (result.stored) return;
          this.putBack(toggle, !wanted);
          this.errorKey.set(result.errorKey || null);
        },
        complete: () => {
          if (!answered) this.putBack(toggle, !wanted);
        },
      });
  }

  private putBack(toggle: HTMLInputElement, value: boolean): void {
    toggle.checked = value;
    this.enabled.set(value);
  }
}
