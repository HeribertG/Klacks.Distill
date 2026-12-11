// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The block "Erweitert" below the accounts card of the settings page, closed until the owner opens it: it says whether the
 * built-in Microsoft sign-in runs with the standard of Distill, with an own application id or is switched off, and lets the owner
 * enter an own id or go back to the standard. The server asks for a fresh confirmation of the sign-in for both writes; the
 * interceptor opens that dialog and repeats the request. The id is checked here by the rule of the server before it is sent, and
 * a malformed one is named while the owner types. Both commands are icons with a tooltip; the Enter key sends nothing.
 * @param draft - What the owner typed into the field
 * @param busy - True while a write is open
 * @param messageKey - i18n key of the answer to the last write; null when there is none
 * @param invalid - True while the field holds something that is not a well-formed id
 * @param shownKey - i18n key of the line below the commands: the malformed id first, else the answer to the last write
 */
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { finalize, Observable } from 'rxjs';
import { MicrosoftAdvancedPageService } from '../../../../application/mailboxes/microsoft-advanced-page.service';
import { WriteResult } from '../../../../application/shared/write-result.interface';
import {
  MICROSOFT_ADVANCED_KEYS,
  MICROSOFT_CLIENT_ID_MAX_LENGTH,
  MICROSOFT_CLIENT_ID_PATTERN,
} from '../../../../domain/constants/microsoft-advanced.constants';
import { IconCommandDirective } from '../../../shared/icon-command/icon-command.directive';
import { MICROSOFT_ADVANCED_ICONS } from './microsoft-advanced-icons.constants';
import { ExplainButtonComponent } from '../../../shared/explain-button/explain-button.component';

@Component({
  selector: 'app-microsoft-advanced',
  imports: [ExplainButtonComponent, TranslateModule, FaIconComponent, IconCommandDirective],
  templateUrl: './microsoft-advanced.component.html',
  styleUrl: './microsoft-advanced.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [MicrosoftAdvancedPageService],
})
export class MicrosoftAdvancedComponent {
  protected readonly page = inject(MicrosoftAdvancedPageService);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly icons = MICROSOFT_ADVANCED_ICONS;
  protected readonly maxLength = MICROSOFT_CLIENT_ID_MAX_LENGTH;
  protected readonly draft = signal('');
  protected readonly busy = signal(false);
  protected readonly messageKey = signal<string | null>(null);
  protected readonly stateKey = computed(() => {
    const settings = this.page.settings();
    if (settings === null) return null;
    if (settings.ownClientId !== null) return MICROSOFT_ADVANCED_KEYS.own;
    return settings.ready ? MICROSOFT_ADVANCED_KEYS.standard : MICROSOFT_ADVANCED_KEYS.off;
  });
  protected readonly invalid = computed(() => this.draft().trim() !== '' && !MICROSOFT_CLIENT_ID_PATTERN.test(this.draft().trim()));
  protected readonly shownKey = computed(() => (this.invalid() ? MICROSOFT_ADVANCED_KEYS.invalid : this.messageKey()));
  protected readonly canSave = computed(() => !this.busy() && this.draft().trim() !== '' && !this.invalid());
  protected readonly canReset = computed(() => !this.busy() && (this.page.settings()?.ownClientId ?? null) !== null);

  constructor() {
    this.page.load();
  }

  protected edit(value: string): void {
    this.draft.set(value);
    this.messageKey.set(null);
  }

  protected save(): void {
    if (!this.canSave()) return;
    this.run(this.page.save(this.draft().trim()), MICROSOFT_ADVANCED_KEYS.saved);
  }

  protected reset(): void {
    if (!this.canReset()) return;
    this.run(this.page.reset(), MICROSOFT_ADVANCED_KEYS.resetDone);
  }

  private run(request: Observable<WriteResult>, doneKey: string): void {
    this.busy.set(true);
    this.messageKey.set(null);
    request
      .pipe(
        finalize(() => this.busy.set(false)),
        takeUntilDestroyed(this.destroyRef),
      )
      .subscribe((result) => {
        if (result.sessionEnded) return;
        if (result.errorKey !== null) {
          this.messageKey.set(result.errorKey);
          return;
        }
        this.draft.set('');
        this.messageKey.set(doneKey);
      });
  }
}
