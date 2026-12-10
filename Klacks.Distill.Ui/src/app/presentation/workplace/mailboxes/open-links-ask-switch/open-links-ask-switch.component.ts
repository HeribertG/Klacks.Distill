// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The switch of a Microsoft mailbox whose open links in Outlook are not set up (it shows nothing once they are): on, a note of the mailbox offers the setup (the open
 * icon with a gear); off ("do not ask again"), the open icon opens Outlook on the web at the inbox instead, with no extra
 * permission. What it does is in a collapsed explanation. A change is stored at once through the page service of the card "Konten"
 * and counts as the one action of the account; while another action runs on it the switch is locked. A refused change puts the switch
 * back and says why under it (nothing for a 401, and nothing when the recovery-way toast already said it); a change refused before
 * it is sent, because another action already runs on the account, puts it back without a text. The shown state follows every new
 * list entry of the account.
 * @param account - The account as the list showed it last
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, input, linkedSignal, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { TranslateModule } from '@ngx-translate/core';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { openLinksEnabled } from '../../../../application/mailboxes/open-links-state.helper';
import { SourceAccountSummary } from '../../../../domain/models/mailboxes/source-account-summary.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const SWITCH_PREFIX = 'open-links-ask-';
const HINT_SUFFIX = '-hint';
const ERROR_SUFFIX = '-error';

@Component({
  selector: 'app-open-links-ask-switch',
  imports: [TranslateModule, ExplanationComponent],
  templateUrl: './open-links-ask-switch.component.html',
  styleUrl: './open-links-ask-switch.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OpenLinksAskSwitchComponent {
  private readonly page = inject(MailboxesPageService);
  private readonly destroyRef = inject(DestroyRef);

  readonly account = input.required<SourceAccountSummary>();

  protected readonly shown = computed(() => !openLinksEnabled(this.account().mailOpenLinkState));
  protected readonly errorKey = signal<string | null>(null);
  protected readonly switchId = computed(() => SWITCH_PREFIX + this.account().id);
  protected readonly hintId = computed(() => this.switchId() + HINT_SUFFIX);
  protected readonly errorId = computed(() => this.switchId() + ERROR_SUFFIX);
  protected readonly describedBy = computed(() => (this.errorKey() ? `${this.hintId()} ${this.errorId()}` : this.hintId()));
  protected readonly asking = linkedSignal({
    source: this.account,
    computation: (account: SourceAccountSummary) => account.mailOpenLinksDeclined !== true,
  });
  protected readonly busy = computed(() => this.page.activity()[this.account().id] !== undefined);

  protected change(toggle: HTMLInputElement): void {
    const wanted = toggle.checked;
    let answered = false;
    this.asking.set(wanted);
    this.errorKey.set(null);
    this.page
      .changeOpenLinksDeclined(this.account().id, !wanted)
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
    this.asking.set(value);
  }
}
