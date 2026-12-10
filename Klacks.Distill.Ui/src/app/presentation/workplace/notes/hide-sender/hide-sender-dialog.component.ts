// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog "Solche nicht mehr in Distill" of a mail note: makes a rule of the sender blocklist, so new mail of this sender stays in the
 * mailbox but becomes no note and never goes to the AI. It shows the sender address read only (the server takes the sender from
 * the stored note), an optional field "Wort im Betreff" (empty at the start; trimmed before sending, empty means every subject),
 * the choice "Ganze Domain ausblenden" with the domain beside it and, while it is on, a warning that every address of that domain
 * is hidden (also real messages and security notices of the service), and "Diese Notiz als erledigt markieren" (on at the start;
 * only when the note can be marked done). A note of a recognised service (LinkedIn, GitHub …) offers no whole domain: that would also
 * hide the genuine security notices of the service; the API refuses it as well (400 WholeDomain, shown as one text). The
 * domain counts as a recognised service by the domain itself (also its sub-domains), whatever the check of the mail said. A sender
 * that is not verified gets a hint below the address: it might be forged, and a rule then also hides mail of the real sender. Confirm sends one request; while it runs the fields are frozen and the dialog cannot be
 * closed. A success closes the dialog with whether the note is to be marked done; a twin rule shows its text at the word field,
 * every other refusal one text for the dialog. Cancel and Esc close it without a request. Open it with openGuardedDialog and
 * HIDE_SENDER_DIALOG_TITLE_ID, then configure().
 * @param target - The note: its id, its sender address, whether it can be marked done, whether its domain is of a recognised service and whether its sender is verified
 * @param subjectPhrase - The text of the field "Wort im Betreff"
 * @param wholeDomain - The whole domain is hidden instead of the one address
 * @param markDone - The note is marked done after the rule was made
 * @param busy - The request runs
 * @param subjectErrorKey - i18n key of the refusal of the word; null when there is none
 * @param errorKey - i18n key of any other refusal; null when there is none
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule } from '@ngx-translate/core';
import { finalize } from 'rxjs';
import { SenderBlockAddService } from '../../../../application/sender-block/sender-block-add.service';
import { SenderBlockLimits } from '../../../../domain/constants/sender-block.constants';
import { senderDomainOf } from '../../../../domain/helpers/sender-block-offer.helper';
import { SenderBlockWriteResult } from '../../../../domain/models/sender-block/sender-block-write-result.interface';
import { HideSenderResult } from './hide-sender-result.interface';
import { HideSenderTarget } from './hide-sender-target.interface';

const NO_TARGET: HideSenderTarget = { messageRefId: '', senderAddress: '', offersDone: false, knownService: false, senderVerified: false };

@Component({
  selector: 'app-hide-sender-dialog',
  imports: [TranslateModule],
  providers: [SenderBlockAddService],
  templateUrl: './hide-sender-dialog.component.html',
  styleUrl: './hide-sender-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class HideSenderDialogComponent {
  private readonly flow = inject(SenderBlockAddService);
  private readonly activeModal = inject(NgbActiveModal);
  private readonly destroyRef = inject(DestroyRef);

  readonly subjectMaxLength = SenderBlockLimits.SUBJECT_PHRASE_MAX_LENGTH;

  readonly target = signal<HideSenderTarget>(NO_TARGET);
  readonly subjectPhrase = signal('');
  readonly wholeDomain = signal(false);
  readonly markDone = signal(true);
  readonly busy = signal(false);
  readonly subjectErrorKey = signal<string | null>(null);
  readonly errorKey = signal<string | null>(null);

  readonly domain = computed(() => (this.target().knownService ? null : senderDomainOf(this.target().senderAddress)));
  readonly domainParams = computed(() => ({ domain: this.domain() ?? '' }));

  configure(target: HideSenderTarget): void {
    this.target.set(target);
  }

  setSubjectPhrase(value: string): void {
    this.subjectPhrase.set(value);
    this.subjectErrorKey.set(null);
  }

  setWholeDomain(value: boolean): void {
    this.wholeDomain.set(value);
    this.subjectErrorKey.set(null);
  }

  submit(event: Event): void {
    event.preventDefault();
    if (this.busy()) return;
    this.subjectErrorKey.set(null);
    this.errorKey.set(null);
    const phrase = this.subjectPhrase().trim();
    this.busy.set(true);
    this.flow
      .add({ messageRefId: this.target().messageRefId, subjectPhrase: phrase === '' ? null : phrase, wholeDomain: this.wholeDomain() && this.domain() !== null })
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => this.accept(result));
  }

  cancel(): void {
    if (!this.busy()) this.activeModal.dismiss();
  }

  private accept(result: SenderBlockWriteResult): void {
    if (result.sessionEnded) return;
    this.subjectErrorKey.set(result.subjectErrorKey);
    this.errorKey.set(result.errorKey);
    if (result.subjectErrorKey !== null || result.errorKey !== null) return;
    const outcome: HideSenderResult = { markDone: this.target().offersDone && this.markDone() };
    this.activeModal.close(outcome);
  }
}
