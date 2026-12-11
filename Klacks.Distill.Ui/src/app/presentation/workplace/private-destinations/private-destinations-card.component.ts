// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Card "Freigegebene private Ziele" of the section "Konten" of the settings page: the addresses and networks in private networks
 * that Distill on a server may connect to (mail servers and AI providers). On the owner's own computer it shows only a note,
 * because nothing needs approval there. While the IT of the company locked the list, it shows the entries read only and a note.
 * Otherwise the owner approves in two steps, so he always sees what gets stored: he types an address, a network or a server name
 * (with an optional port and note) and takes the command "Prüfen" (or Enter in that field); the card then lists what the text leads to, each address with
 * its state, and offers the command "<address> freigeben" at every address that can be approved (an address of the server itself only once
 * a port is entered). A port text that is not empty and no whole number from 1 to 65535 is refused at the field and sends
 * nothing, it never means every port. Approving stores the address with the port and the note of the fields, shows a toast and empties the
 * fields. Each entry of the list reads as its address with the port and the note, with icon commands to change port and note in
 * place (Enter saves, Escape cancels) and to remove the entry (no confirmation: it is quickly approved again). Every write goes
 * out at once, one at a time. A refusal shows its text at the field the API names or for the whole card. The card provides the
 * page service.
 * @param draftDestination - The text of the field "Adresse, Netz oder Servername"
 * @param draftPort - The text of the field "Port" of a new approval
 * @param draftNote - The text of the field "Notiz" of a new approval
 * @param candidates - What the last check found; null before a check and after the text changed
 * @param editingId - The id of the entry whose editor is open; null when none is
 * @param editPort - The text of the field "Port" of the editor
 * @param editNote - The text of the field "Notiz" of the editor
 * @param busy - A check or a write is running
 * @param destinationErrorKey - i18n key of the refusal of the text to check; null when there is none
 * @param portErrorKey - i18n key of the refusal of the port (of the editor while it is open, else of a new approval); null when there is none
 * @param noteErrorKey - i18n key of the refusal of the note (of the editor while it is open, else of a new approval); null when there is none
 * @param errorKey - i18n key of a refusal that concerns the whole card; null when there is none
 */
import { afterNextRender, ChangeDetectionStrategy, Component, computed, DestroyRef, ElementRef, inject, Injector, OnInit, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { PrivateDestinationsPageService } from '../../../application/private-destinations/private-destinations-page.service';
import { COMMON_SAVED_KEY } from '../../../domain/constants/common-keys.constants';
import { PrivateDestinationsErrorKeys } from '../../../domain/constants/private-destinations-error-keys.constants';
import { PrivateDestinationLimits, PrivateDestinationState } from '../../../domain/constants/private-destinations.constants';
import { GENERIC_ERROR_KEY } from '../../../domain/helpers/error-key.helper';
import { INVALID_PORT, noteOfText, portOfText, privateDestinationLabel } from '../../../domain/helpers/private-destination-text.helper';
import { PrivateDestination } from '../../../domain/models/private-destinations/private-destination.interface';
import { PrivateDestinationCandidate } from '../../../domain/models/private-destinations/private-destination-candidate.interface';
import { PrivateDestinationWriteResult } from '../../../domain/models/private-destinations/private-destination-write-result.interface';
import { ExplanationComponent } from '../../shared/explanation/explanation.component';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { ToastService } from '../../toast/toast.service';
import { PRIVATE_DESTINATIONS_ICONS } from './private-destinations-icons.constants';

const APPROVED_KEY = 'settings.private-destinations.approved';
const DELETED_KEY = 'settings.private-destinations.deleted';
const OWN_ADDRESS_KEY = 'settings.private-destinations.state.own-address';
const PORT_NEEDED_KEY = 'settings.private-destinations.state.port-needed';

const STATE_KEYS: ReadonlyMap<string, string> = new Map([
  [PrivateDestinationState.APPROVABLE, 'settings.private-destinations.state.approvable'],
  [PrivateDestinationState.NOT_PRIVATE, 'settings.private-destinations.state.not-private'],
  [PrivateDestinationState.NEVER_APPROVABLE, 'settings.private-destinations.state.never-approvable'],
]);

@Component({
  selector: 'app-private-destinations-card',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, ExplanationComponent],
  providers: [PrivateDestinationsPageService],
  templateUrl: './private-destinations-card.component.html',
  styleUrl: './private-destinations-card.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class PrivateDestinationsCardComponent implements OnInit {
  protected readonly page = inject(PrivateDestinationsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly injector = inject(Injector);

  protected readonly icons = PRIVATE_DESTINATIONS_ICONS;
  protected readonly destinationMaxLength = PrivateDestinationLimits.DESTINATION_MAX_LENGTH;
  protected readonly noteMaxLength = PrivateDestinationLimits.NOTE_MAX_LENGTH;
  protected readonly portMaxLength = PrivateDestinationLimits.PORT_MAX_LENGTH;

  protected readonly draftDestination = signal('');
  protected readonly draftPort = signal('');
  protected readonly draftNote = signal('');
  protected readonly candidates = signal<readonly PrivateDestinationCandidate[] | null>(null);
  protected readonly editingId = signal<string | null>(null);
  protected readonly editPort = signal('');
  protected readonly editNote = signal('');
  protected readonly busy = signal(false);
  protected readonly destinationErrorKey = signal<string | null>(null);
  protected readonly portErrorKey = signal<string | null>(null);
  protected readonly noteErrorKey = signal<string | null>(null);
  protected readonly errorKey = signal<string | null>(null);

  protected readonly hasPort = computed(() => this.draftPort().trim() !== '');
  protected readonly errorParams = computed(() => ({ max: this.page.destinations()?.maxEntries ?? 0 }));

  private readonly editPortInput = viewChild<ElementRef<HTMLInputElement>>('editPortInput');

  ngOnInit(): void {
    this.page.load();
  }

  protected labelOf(entry: PrivateDestination): string {
    return privateDestinationLabel(entry.network, entry.port);
  }

  protected stateKey(candidate: PrivateDestinationCandidate): string {
    if (candidate.state === PrivateDestinationState.APPROVABLE_WITH_PORT) return this.hasPort() ? OWN_ADDRESS_KEY : PORT_NEEDED_KEY;
    return STATE_KEYS.get(candidate.state) ?? GENERIC_ERROR_KEY;
  }

  protected canApprove(candidate: PrivateDestinationCandidate): boolean {
    return candidate.state === PrivateDestinationState.APPROVABLE || (candidate.state === PrivateDestinationState.APPROVABLE_WITH_PORT && this.hasPort());
  }

  protected setDestination(value: string): void {
    this.draftDestination.set(value);
    this.candidates.set(null);
  }

  protected check(): void {
    if (this.busy()) return;
    this.clearErrors();
    this.candidates.set(null);
    const destination = this.draftDestination().trim();
    if (destination === '') {
      this.destinationErrorKey.set(PrivateDestinationsErrorKeys.DESTINATION_MISSING);
      return;
    }
    this.closeEditor();
    this.busy.set(true);
    this.page
      .resolve(destination)
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        this.showRefusal(result);
        this.candidates.set(result.candidates);
      });
  }

  protected approve(candidate: PrivateDestinationCandidate): void {
    if (this.busy() || !this.canApprove(candidate)) return;
    this.closeEditor();
    this.clearErrors();
    const port = portOfText(this.draftPort());
    if (port === INVALID_PORT) {
      this.portErrorKey.set(PrivateDestinationsErrorKeys.PORT);
      return;
    }
    const request = { network: candidate.network, port, note: noteOfText(this.draftNote()) };
    this.send(this.page.approve(request), APPROVED_KEY, false, () => this.resetForm());
  }

  protected startEdit(entry: PrivateDestination): void {
    if (this.busy()) return;
    this.editingId.set(entry.id);
    this.editPort.set(entry.port === null ? '' : String(entry.port));
    this.editNote.set(entry.note ?? '');
    this.clearErrors();
    afterNextRender(() => this.editPortInput()?.nativeElement.focus(), { injector: this.injector });
  }

  protected cancel(): void {
    if (this.busy()) return;
    this.closeEditor();
    this.clearErrors();
  }

  protected save(): void {
    const id = this.editingId();
    if (this.busy() || id === null) return;
    this.clearErrors();
    const port = portOfText(this.editPort());
    if (port === INVALID_PORT) {
      this.portErrorKey.set(PrivateDestinationsErrorKeys.PORT);
      return;
    }
    const request = { port, note: noteOfText(this.editNote()) };
    this.send(this.page.update(id, request), COMMON_SAVED_KEY, true, () => this.closeEditor());
  }

  protected remove(entry: PrivateDestination): void {
    if (this.busy()) return;
    this.clearErrors();
    this.send(this.page.remove(entry.id), DELETED_KEY, false);
  }

  private send(write: Observable<PrivateDestinationWriteResult>, doneKey: string, goneClosesEditor: boolean, done?: () => void): void {
    this.busy.set(true);
    write
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        this.showRefusal(result);
        const refused = result.destinationErrorKey !== null || result.portErrorKey !== null || result.noteErrorKey !== null || result.errorKey !== null;
        if (refused) {
          if (goneClosesEditor && result.errorKey === PrivateDestinationsErrorKeys.NOT_FOUND) this.closeEditor();
          return;
        }
        done?.();
        this.toast.showSuccess(this.translate.instant(doneKey));
      });
  }

  private showRefusal(result: PrivateDestinationWriteResult): void {
    this.destinationErrorKey.set(result.destinationErrorKey);
    this.portErrorKey.set(result.portErrorKey);
    this.noteErrorKey.set(result.noteErrorKey);
    this.errorKey.set(result.errorKey);
  }

  private resetForm(): void {
    this.draftDestination.set('');
    this.draftPort.set('');
    this.draftNote.set('');
    this.candidates.set(null);
  }

  private closeEditor(): void {
    this.editingId.set(null);
    this.editPort.set('');
    this.editNote.set('');
  }

  private clearErrors(): void {
    this.destinationErrorKey.set(null);
    this.portErrorKey.set(null);
    this.noteErrorKey.set(null);
    this.errorKey.set(null);
  }
}
