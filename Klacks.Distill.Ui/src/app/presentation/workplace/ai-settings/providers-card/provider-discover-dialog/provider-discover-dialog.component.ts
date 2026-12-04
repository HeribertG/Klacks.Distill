// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Dialog "Anbieter entdecken": asks the API which known providers are not stored yet (it checks each address without a key),
 * lists them with a checkbox, the name, the address, whether a key is needed and whether the address answered, and creates
 * the chosen ones one after the other, switched off and without a key. A provider that does not answer cannot be chosen.
 * The list loads when the dialog opens and the dialog can be closed meanwhile (the request is dropped); while the creating
 * runs it cannot be closed or started again. After it the dialog lists what happened to each provider and tells the owner to
 * open the new providers, enter the key and switch them on. A 401 closes the dialog without a text; when the dialog is
 * destroyed during the creating (also when the page ends), no toast follows. When the creating has ended, the status line
 * says how many providers were added (a screen reader announces it) and the focus moves to the close button. Open it with
 * openGuardedDialog and the injector of the page, so it shares the page service.
 * @param loading - True while the list loads
 * @param busy - True while the chosen providers are created
 * @param finished - True when the creating has ended
 * @param errorKey - i18n key of the error text of the list that failed to load; null when it loaded
 * @param candidates - The providers that can be added
 * @param selectedIds - The ids of the chosen providers
 * @param results - What happened to each provider, in the order they were created; empty before the creating
 */
import {
  afterNextRender,
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  Injector,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { NgbActiveModal } from '@ng-bootstrap/ng-bootstrap';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { AiSettingsPageService } from '../../../../../application/ai-settings/ai-settings-page.service';
import { CandidateImportResult } from '../../../../../application/ai-settings/candidate-import-result.interface';
import { httpsLinkOf } from '../../../../../domain/helpers/https-link.helper';
import { ProviderCandidate } from '../../../../../domain/models/llm/provider-candidate.interface';
import { ToastService } from '../../../../toast/toast.service';
import {
  CONNECTIVITY_ICONS,
  CONNECTIVITY_TEXT_KEYS,
  DOCS_ICON,
  IMPORT_STATUS_ICONS,
  IMPORT_STATUS_TEXT_KEYS,
  UNREACHABLE,
} from './provider-discover.constants';
import { ExplanationComponent } from '../../../../shared/explanation/explanation.component';

const IMPORTED_KEY = 'ai-settings.provider.discover-imported';

@Component({
  selector: 'app-provider-discover-dialog',
  imports: [TranslateModule, FaIconComponent, ExplanationComponent],
  templateUrl: './provider-discover-dialog.component.html',
  styleUrl: './provider-discover-dialog.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ProviderDiscoverDialogComponent {
  private readonly page = inject(AiSettingsPageService);
  private readonly toast = inject(ToastService);
  private readonly translate = inject(TranslateService);
  private readonly destroyRef = inject(DestroyRef);

  private readonly closeButton = viewChild<ElementRef<HTMLButtonElement>>('closeButton');

  readonly activeModal = inject(NgbActiveModal);

  readonly importedKey = IMPORTED_KEY;
  readonly docsIcon = DOCS_ICON;
  readonly connectivityIcons = CONNECTIVITY_ICONS;
  readonly connectivityTextKeys = CONNECTIVITY_TEXT_KEYS;
  readonly importIcons = IMPORT_STATUS_ICONS;
  readonly importTextKeys = IMPORT_STATUS_TEXT_KEYS;

  readonly loading = signal(true);
  readonly busy = signal(false);
  readonly finished = signal(false);
  readonly errorKey = signal<string | null>(null);
  readonly candidates = signal<readonly ProviderCandidate[]>([]);
  readonly selectedIds = signal<ReadonlySet<string>>(new Set());
  readonly results = signal<readonly CandidateImportResult[]>([]);

  readonly selectedCount = computed(() => this.selectedIds().size);
  readonly createdCount = computed(() => this.results().filter((result) => result.status === 'created').length);

  constructor() {
    this.focusCloseWhenFinished();
    this.page
      .discoverProviders()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((outcome) => {
        this.loading.set(false);
        if (outcome.sessionEnded) {
          this.activeModal.dismiss();
          return;
        }
        this.errorKey.set(outcome.errorKey);
        this.candidates.set(outcome.candidates);
      });
  }

  isSelectable(candidate: ProviderCandidate): boolean {
    return candidate.connectivity !== UNREACHABLE;
  }

  isSelected(providerId: string): boolean {
    return this.selectedIds().has(providerId);
  }

  docsLink(candidate: ProviderCandidate): string | null {
    return httpsLinkOf(candidate.docsUrl);
  }

  toggle(candidate: ProviderCandidate, checked: boolean): void {
    if (this.busy() || !this.isSelectable(candidate)) return;
    const next = new Set(this.selectedIds());
    if (checked) {
      next.add(candidate.providerId);
    } else {
      next.delete(candidate.providerId);
    }
    this.selectedIds.set(next);
  }

  cancel(): void {
    this.activeModal.dismiss();
  }

  close(): void {
    this.activeModal.close(true);
  }

  adopt(): void {
    if (this.busy() || this.finished()) return;
    const chosen = this.candidates().filter((candidate) => this.isSelectable(candidate) && this.isSelected(candidate.providerId));
    if (chosen.length === 0) return;
    this.busy.set(true);
    const subscription = this.page.importProviders(chosen).subscribe({
      next: (result) => this.results.update((list) => [...list, result]),
      complete: () => {
        this.busy.set(false);
        this.finish();
      },
    });
    this.destroyRef.onDestroy(() => subscription.unsubscribe());
  }

  private focusCloseWhenFinished(): void {
    const injector = inject(Injector);
    effect(() => {
      if (!this.finished()) return;
      afterNextRender(() => this.closeButton()?.nativeElement.focus(), { injector });
    });
  }

  private finish(): void {
    if (this.results().some((result) => result.sessionEnded)) {
      this.activeModal.dismiss();
      return;
    }
    this.finished.set(true);
    const created = this.createdCount();
    if (created > 0) {
      this.toast.showSuccess(this.translate.instant(IMPORTED_KEY, { count: created }));
    }
  }
}
