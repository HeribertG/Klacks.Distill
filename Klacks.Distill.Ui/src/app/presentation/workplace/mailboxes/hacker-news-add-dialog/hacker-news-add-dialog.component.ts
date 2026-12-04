// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog that connects a Hacker News account in one form for someone without technical knowledge: it says what Distill reads
 * (only the direct replies of other people to the own comments and stories; votes and everything else are ignored), that it
 * never signs in or writes anything and needs no key because it reads only what Hacker News shows to everyone, and what an AI
 * gets in the mode "Summarise with AI". The form has one field for the public user name (spelling and case count; the account
 * needs at least one comment or story), an optional name, the processing mode with the preview switch. The user name is checked
 * before sending by the same rule as the API (1 to 32 letters, digits, "-" or "_"); then one request creates the account and
 * the last screen names the user and the mode. While Hacker News is asked, the fields are frozen and the dialog cannot be
 * closed; once the account exists, closing (also Esc) hands the result over. Every refusal has its own sentence. When the session
 * ends or the page behind the dialog ends, the dialog closes by itself. Open it with openGuardedDialog, the page's injector, a
 * static backdrop, dismissWhenOwnerEnds false and canLeave = allowDismiss().
 * @param userName - The text of the user name field
 * @param displayName - The typed name of the account; empty = the user name
 * @param mode - The chosen processing mode
 * @param previewEnabled - The preview switch
 * @param userNameErrorKey - i18n key of a problem with the user name found before sending; null when there is none
 */
import { afterNextRender, ChangeDetectionStrategy, Component, effect, ElementRef, inject, Injector, signal, untracked } from '@angular/core';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { HackerNewsAddFlowService } from '../../../../application/hacker-news/hacker-news-add-flow.service';
import { MailboxesPageService } from '../../../../application/mailboxes/mailboxes-page.service';
import { HackerNewsConstants } from '../../../../domain/constants/hacker-news.constants';
import { MailboxLimits } from '../../../../domain/constants/mailbox-limits.constants';
import { DISTILL_MODE, NOTIFY_ONLY_MODE } from '../../../../domain/constants/source-kinds.constants';
import { hackerNewsUserNameErrorKey } from '../../../../domain/helpers/hacker-news-user-name.helper';
import { HackerNewsAccountCreated } from '../../../../domain/models/hacker-news/hacker-news-account-created.interface';
import { SourceProcessingMode } from '../../../../domain/models/mailboxes/source-processing-mode.type';
import { ProcessingModeChoiceComponent } from '../processing-mode-choice/processing-mode-choice.component';
import { HACKER_NEWS_DISTILL_HINT_KEY } from '../processing-mode-text-keys.constants';
import { HackerNewsAddResult } from './hacker-news-add-result.interface';
import { ExplanationComponent } from '../../../shared/explanation/explanation.component';

const FINISH_ID = 'hacker-news-add-finish';
const USER_NAME_ID = 'hacker-news-add-user-name';

@Component({
  selector: 'app-hacker-news-add-dialog',
  imports: [TranslateModule, ProcessingModeChoiceComponent, ExplanationComponent],
  providers: [HackerNewsAddFlowService],
  templateUrl: './hacker-news-add-dialog.component.html',
  styleUrl: './hacker-news-add-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HackerNewsAddDialogComponent {
  readonly flow = inject(HackerNewsAddFlowService);
  private readonly page = inject(MailboxesPageService);
  private readonly activeModal = inject(NgbActiveModal);
  private readonly hostElement = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly injector = inject(Injector);
  private left = false;
  private sentName = '';

  readonly nameMaxLength = MailboxLimits.NAME_MAX_LENGTH;
  readonly userNameMaxLength = HackerNewsConstants.USER_NAME_INPUT_MAX_LENGTH;
  readonly notifyOnlyMode = NOTIFY_ONLY_MODE;
  readonly distillHintKey = HACKER_NEWS_DISTILL_HINT_KEY;

  readonly userName = signal('');
  readonly displayName = signal('');
  readonly mode = signal<SourceProcessingMode>(DISTILL_MODE);
  readonly previewEnabled = signal(true);
  readonly userNameErrorKey = signal<string | null>(null);

  readonly busy = this.flow.busy;

  constructor() {
    effect(() => {
      if (this.flow.sessionEnded() || this.page.gone()) untracked(() => this.leave());
    });
    effect(() => {
      if (this.flow.created() === null) return;
      untracked(() =>
        afterNextRender(() => this.hostElement.querySelector<HTMLElement>(`#${FINISH_ID}`)?.focus(), { injector: this.injector }),
      );
    });
  }

  setUserName(value: string): void {
    this.userName.set(value);
    this.userNameErrorKey.set(null);
    this.flow.clearRefusal();
  }

  setDisplayName(value: string): void {
    this.displayName.set(value);
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.flow.busy() || this.flow.created() !== null) return;
    this.flow.clearRefusal();
    const problem = hackerNewsUserNameErrorKey(this.userName());
    this.userNameErrorKey.set(problem);
    if (problem !== null) {
      this.hostElement.querySelector<HTMLElement>(`#${USER_NAME_ID}`)?.focus();
      return;
    }
    const name = this.displayName().trim();
    this.sentName = name;
    this.flow.create({
      userName: this.userName().trim(),
      ...(name === '' ? {} : { displayName: name }),
      processingMode: this.mode(),
      notifyPreviewEnabled: this.previewEnabled(),
    });
  }

  allowDismiss(): boolean {
    if (this.flow.busy()) return false;
    if (this.flow.created() !== null) {
      this.leave();
      return false;
    }
    return true;
  }

  finish(): void {
    this.leave();
  }

  cancel(): void {
    this.leave();
  }

  private leave(): void {
    if (this.left) return;
    this.left = true;
    const created = this.flow.created();
    if (created === null) {
      this.activeModal.dismiss();
      return;
    }
    this.activeModal.close(this.resultOf(created));
  }

  private resultOf(created: HackerNewsAccountCreated): HackerNewsAddResult {
    const sent = this.sentName;
    return { accountId: created.accountId, displayName: sent !== '' ? sent : created.userName };
  }
}
