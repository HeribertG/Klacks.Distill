// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Small dialog that asks what is to be added: a mailbox (the mailbox dialog follows), a Slack account (the Slack dialog
 * follows), a Telegram account (the Telegram dialog follows) a Mastodon account (the Mastodon dialog follows) a Hacker News account (the Hacker News dialog follows) or a Discourse forum (the Discourse dialog follows), each with one plain sentence. It closes with the choice and is dismissed on cancel, Esc or a click on the
 * backdrop. Open it with openGuardedDialog and the page's injector.
 */
import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { AccountKindChoice } from './account-kind-choice.type';

const MAIL_CHOICE: AccountKindChoice = 'mail';
const SLACK_CHOICE: AccountKindChoice = 'slack';
const TELEGRAM_CHOICE: AccountKindChoice = 'telegram';
const MASTODON_CHOICE: AccountKindChoice = 'mastodon';
const HACKER_NEWS_CHOICE: AccountKindChoice = 'hacker-news';
const DISCOURSE_CHOICE: AccountKindChoice = 'discourse';

@Component({
  selector: 'app-account-kind-dialog',
  imports: [TranslateModule],
  templateUrl: './account-kind-dialog.component.html',
  styleUrl: './account-kind-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AccountKindDialogComponent {
  readonly activeModal = inject(NgbActiveModal);

  chooseMail(): void {
    this.activeModal.close(MAIL_CHOICE);
  }

  chooseSlack(): void {
    this.activeModal.close(SLACK_CHOICE);
  }

  chooseTelegram(): void {
    this.activeModal.close(TELEGRAM_CHOICE);
  }

  chooseMastodon(): void {
    this.activeModal.close(MASTODON_CHOICE);
  }

  chooseHackerNews(): void {
    this.activeModal.close(HACKER_NEWS_CHOICE);
  }

  chooseDiscourse(): void {
    this.activeModal.close(DISCOURSE_CHOICE);
  }
}
