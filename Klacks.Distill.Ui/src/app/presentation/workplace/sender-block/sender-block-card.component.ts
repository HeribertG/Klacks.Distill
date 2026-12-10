// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Ausgeblendete Absender" of the section "Konten" of the settings page: the rules of the sender blocklist for mail, newest
 * first. A rule names the sender in bold (an address, or a domain marked "ganze Domain"), the word in the subject when it has one,
 * and how often it held a mail back with the time of the last one ("noch nie" before the first). Each rule has icon commands to
 * change the word in the subject and to delete it; there is no plus, because a rule is made from a mail note with its icon
 * "Solche nicht mehr in Distill". Changing happens in place in a small editor with one field and icon commands to save or cancel;
 * Enter saves, Escape cancels, an empty field removes the word. Every write goes out at once, one at a time. A refusal shows its
 * text at the field (the same rule exists already) or for the whole card (the rule no longer exists, a session signed in with a
 * recovery code, Distill does not answer); a success closes the editor and shows a toast. A delete needs no confirmation. The
 * explanation says that matched mails stay in the mailbox but get no note and never go to the AI, and that warnings of forged
 * senders always appear. The card provides the page service.
 * @param editingId - The id of the rule whose editor is open; null when none is
 * @param draftSubject - The text of the field "Wort im Betreff"
 * @param busy - A write is running
 * @param subjectErrorKey - i18n key of the refusal of the word; null when there is none
 * @param errorKey - i18n key of a refusal that concerns the whole card; null when there is none
 */
import { afterNextRender, ChangeDetectionStrategy, Component, DestroyRef, ElementRef, inject, Injector, OnInit, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { LanguageService } from '../../../application/preferences/language.service';
import { SenderBlockRulesPageService } from '../../../application/sender-block/sender-block-rules-page.service';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import { SenderBlockErrorKeys } from '../../../domain/constants/sender-block-error-keys.constants';
import { SENDER_BLOCK_DOMAIN_SCOPE, SenderBlockLimits } from '../../../domain/constants/sender-block.constants';
import { SenderBlockRule } from '../../../domain/models/sender-block/sender-block-rule.interface';
import { SenderBlockWriteResult } from '../../../domain/models/sender-block/sender-block-write-result.interface';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { TimestampPipe } from '../../shared/pipes/timestamp.pipe';
import { ToastService } from '../../toast/toast.service';
import { SENDER_BLOCK_ICONS } from './sender-block-icons.constants';

const DELETED_KEY = 'settings.sender-block.deleted';

@Component({
  selector: 'app-sender-block-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent, TimestampPipe],
  providers: [SenderBlockRulesPageService],
  templateUrl: './sender-block-card.component.html',
  styleUrl: './sender-block-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SenderBlockCardComponent implements OnInit {
  protected readonly page = inject(SenderBlockRulesPageService);
  protected readonly language = inject(LanguageService).language;
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);

  protected readonly icons = SENDER_BLOCK_ICONS;
  protected readonly subjectMaxLength = SenderBlockLimits.SUBJECT_PHRASE_MAX_LENGTH;

  protected readonly editingId = signal<string | null>(null);
  protected readonly draftSubject = signal('');
  protected readonly busy = signal(false);
  protected readonly subjectErrorKey = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);

  private readonly subjectInput = viewChild<ElementRef<HTMLInputElement>>('subjectInput');

  ngOnInit(): void {
    this.page.load();
  }

  protected isDomain(rule: SenderBlockRule): boolean {
    return rule.scope === SENDER_BLOCK_DOMAIN_SCOPE;
  }

  protected hasHits(rule: SenderBlockRule): boolean {
    return rule.hitCount > 0 && rule.lastHitUtc !== null;
  }

  protected startEdit(rule: SenderBlockRule): void {
    if (this.busy()) return;
    this.editingId.set(rule.id);
    this.draftSubject.set(rule.subjectPhrase ?? '');
    this.clearErrors();
    afterNextRender(() => this.subjectInput()?.nativeElement.focus(), { injector: this.injector });
  }

  protected cancel(): void {
    if (this.busy()) return;
    this.close();
  }

  protected save(): void {
    const id = this.editingId();
    if (this.busy() || id === null) return;
    this.clearErrors();
    const phrase = this.draftSubject().trim();
    this.send(this.page.update(id, { subjectPhrase: phrase === '' ? null : phrase }), COMMON_SAVED_KEY, true);
  }

  protected remove(rule: SenderBlockRule): void {
    if (this.busy()) return;
    this.clearErrors();
    this.send(this.page.remove(rule.id), DELETED_KEY, false);
  }

  private send(write: Observable<SenderBlockWriteResult>, doneKey: string, closeEditor: boolean): void {
    this.busy.set(true);
    write
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        this.subjectErrorKey.set(result.subjectErrorKey);
        this.errorKey.set(result.errorKey);
        const refused = result.subjectErrorKey !== null || result.errorKey !== null;
        if (closeEditor && (!refused || result.errorKey === SenderBlockErrorKeys.RULE_NOT_FOUND)) this.close(false);
        if (!refused) this.toast.showSuccess(this.translate.instant(doneKey));
      });
  }

  private close(clear = true): void {
    this.editingId.set(null);
    this.draftSubject.set('');
    if (clear) this.clearErrors();
  }

  private clearErrors(): void {
    this.subjectErrorKey.set(null);
    this.errorKey.set(null);
  }
}
