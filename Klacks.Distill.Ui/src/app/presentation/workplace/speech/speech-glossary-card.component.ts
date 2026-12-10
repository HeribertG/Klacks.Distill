// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Namensliste" of the section "Sprache" of the settings page: names that Distill writes correctly after the speech recognition
 * (a mishearing is replaced by its name, only as a whole word). It shows the built-in names read only in one muted line and lists the
 * own entries (the name in bold, its mishearings muted and comma-separated) with icon commands to change or delete an entry; the
 * plus in the head adds one. Adding and changing happen in place in a small editor with the fields "Name" and "Verhörer" (a
 * comma-separated text, split and trimmed before sending) and icon commands to save or cancel; Enter saves and Escape cancels.
 * There is no form and no save button: every write goes out at once, one at a time. A refusal shows its text at the field the API
 * names, or for the whole card (the list is full, the entry no longer exists, Distill does not answer); a success closes the
 * editor and shows a toast. A delete needs no confirmation: the entry is quickly added again. The card provides the page service.
 * @param adding - The editor of a new entry is open
 * @param editingId - The id of the own entry whose editor is open; null when none is
 * @param draftTerm - The text of the field "Name"
 * @param draftMishearings - The text of the field "Verhörer"
 * @param busy - A write is running
 * @param termErrorKey - i18n key of the refusal of the name; null when there is none
 * @param mishearingsErrorKey - i18n key of the refusal of the mishearings; null when there is none
 * @param errorKey - i18n key of a refusal that concerns the whole card; null when there is none
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, OnInit, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { NgTemplateOutlet } from '@angular/common';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { SpeechGlossaryPageService } from '../../../application/speech/speech-glossary-page.service';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import { SpeechGlossaryErrorKeys } from '../../../domain/constants/speech-glossary-error-keys.constants';
import { SPEECH_GLOSSARY_LIST_SEPARATOR, SpeechGlossaryLimits } from '../../../domain/constants/speech-glossary.constants';
import { joinMishearings, splitMishearings } from '../../../domain/helpers/speech-glossary-mishearings.helper';
import { SpeechGlossaryEntry } from '../../../domain/models/speech/speech-glossary-entry.interface';
import { SpeechGlossaryWriteResult } from '../../../domain/models/speech/speech-glossary-write-result.interface';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../toast/toast.service';
import { SPEECH_GLOSSARY_ICONS } from './speech-glossary-icons.constants';

const DELETED_KEY = 'settings.speech.glossary.deleted';

@Component({
  selector: 'app-speech-glossary-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent, NgTemplateOutlet],
  providers: [SpeechGlossaryPageService],
  templateUrl: './speech-glossary-card.component.html',
  styleUrl: './speech-glossary-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SpeechGlossaryCardComponent implements OnInit {
  protected readonly page = inject(SpeechGlossaryPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);

  protected readonly icons = SPEECH_GLOSSARY_ICONS;
  protected readonly textMaxLength = SpeechGlossaryLimits.TEXT_MAX_LENGTH;

  protected readonly adding = signal(false);
  protected readonly editingId = signal<string | null>(null);
  protected readonly draftTerm = signal('');
  protected readonly draftMishearings = signal('');
  protected readonly busy = signal(false);
  protected readonly termErrorKey = signal<string | null>(null);
  protected readonly mishearingsErrorKey = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);

  protected readonly editorOpen = computed(() => this.adding() || this.editingId() !== null);
  protected readonly builtInParams = computed(() => {
    const terms = (this.page.glossary()?.builtIn ?? []).map((entry) => entry.term);
    return terms.length === 0 ? null : { terms: terms.join(SPEECH_GLOSSARY_LIST_SEPARATOR) };
  });

  private readonly termInput = viewChild<ElementRef<HTMLInputElement>>('termInput');

  ngOnInit(): void {
    this.page.load();
  }

  protected mishearingsOf(entry: SpeechGlossaryEntry): string {
    return joinMishearings(entry.mishearings);
  }

  protected startAdd(): void {
    if (this.busy()) return;
    this.open(null, '', '');
  }

  protected startEdit(entry: SpeechGlossaryEntry): void {
    if (this.busy()) return;
    this.open(entry.id, entry.term, joinMishearings(entry.mishearings));
  }

  protected cancel(): void {
    if (this.busy()) return;
    this.close();
  }

  protected save(): void {
    if (this.busy() || !this.editorOpen()) return;
    const term = this.draftTerm().trim();
    this.clearErrors();
    if (term === '') {
      this.termErrorKey.set(SpeechGlossaryErrorKeys.TERM_MISSING);
      return;
    }
    const request = { term, mishearings: splitMishearings(this.draftMishearings()) };
    const id = this.editingId();
    this.send(id === null ? this.page.add(request) : this.page.update(id, request), COMMON_SAVED_KEY, true);
  }

  protected remove(entry: SpeechGlossaryEntry): void {
    if (this.busy()) return;
    this.clearErrors();
    this.send(this.page.remove(entry.id), DELETED_KEY, false);
  }

  private send(write: Observable<SpeechGlossaryWriteResult>, doneKey: string, closeEditor: boolean): void {
    this.busy.set(true);
    write
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        this.termErrorKey.set(result.termErrorKey);
        this.mishearingsErrorKey.set(result.mishearingsErrorKey);
        this.errorKey.set(result.errorKey);
        const refused = result.termErrorKey !== null || result.mishearingsErrorKey !== null || result.errorKey !== null;
        if (closeEditor && (!refused || result.errorKey === SpeechGlossaryErrorKeys.NOT_FOUND)) this.close(false);
        if (!refused) this.toast.showSuccess(this.translate.instant(doneKey));
      });
  }

  private open(id: string | null, term: string, mishearings: string): void {
    this.adding.set(id === null);
    this.editingId.set(id);
    this.draftTerm.set(term);
    this.draftMishearings.set(mishearings);
    this.clearErrors();
    afterNextRender(() => this.termInput()?.nativeElement.focus(), { injector: this.injector });
  }

  private close(clear = true): void {
    this.adding.set(false);
    this.editingId.set(null);
    this.draftTerm.set('');
    this.draftMishearings.set('');
    if (clear) this.clearErrors();
  }

  private clearErrors(): void {
    this.termErrorKey.set(null);
    this.mishearingsErrorKey.set(null);
    this.errorKey.set(null);
  }
}
