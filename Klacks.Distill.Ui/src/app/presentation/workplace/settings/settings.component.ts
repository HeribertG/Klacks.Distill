// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page "Einstellungen": the AI (providers, models, general) and the accounts (mailboxes, Slack, Telegram), each in a section
 * with a header that opens and closes it (all open when the page opens; a closed section stays in the page, only hidden, so its
 * data and open dialogs are not lost). A link to the page with the fragment "accounts" (the old accounts page, the dashboard)
 * opens the accounts section and scrolls to its card, and scrolls once more when both sections have their first answer (the cards
 * above grow then and push the accounts card down). Profile, theme and language stay on the profile page.
 * @param open - Which sections are open
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, Injector, afterNextRender, signal, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import { SETTINGS_ACCOUNTS_FRAGMENT } from '../../../domain/constants/app-paths.constants';
import { SettingsSectionHeaderComponent } from '../../shared/settings-section-header/settings-section-header.component';
import { AiSettingsComponent } from '../ai-settings/ai-settings.component';
import { AccountsCardComponent } from '../mailboxes/accounts-card.component';
import { SettingsSection } from './settings-section.type';

const SECTION_COUNT = 2;

@Component({
  selector: 'app-settings',
  imports: [TranslateModule, SettingsSectionHeaderComponent, AiSettingsComponent, AccountsCardComponent],
  templateUrl: './settings.component.html',
  styleUrl: './settings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly accountsFragment = SETTINGS_ACCOUNTS_FRAGMENT;
  private readonly answered = new Set<SettingsSection>();
  private scrollAgainWhenAnswered = false;

  protected readonly open = signal<Readonly<Record<SettingsSection, boolean>>>({ ai: true, accounts: true });

  ngOnInit(): void {
    this.route.fragment.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((fragment) => {
      if (fragment === SETTINGS_ACCOUNTS_FRAGMENT) this.revealAccounts();
    });
  }

  protected isOpen(section: SettingsSection): boolean {
    return this.open()[section];
  }

  protected toggle(section: SettingsSection): void {
    this.open.update((state) => ({ ...state, [section]: !state[section] }));
  }

  protected onLoaded(section: SettingsSection): void {
    this.answered.add(section);
    if (this.scrollAgainWhenAnswered && this.answered.size === SECTION_COUNT) {
      this.scrollAgainWhenAnswered = false;
      this.scrollToAccounts();
    }
  }

  private revealAccounts(): void {
    this.open.update((state) => ({ ...state, accounts: true }));
    this.scrollAgainWhenAnswered = this.answered.size < SECTION_COUNT;
    this.scrollToAccounts();
  }

  private scrollToAccounts(): void {
    afterNextRender(() => document.getElementById(SETTINGS_ACCOUNTS_FRAGMENT)?.scrollIntoView({ block: 'start' }), { injector: this.injector });
  }
}
