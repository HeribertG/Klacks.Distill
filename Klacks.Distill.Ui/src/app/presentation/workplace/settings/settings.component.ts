// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page "Einstellungen": the AI (providers, models, general), the accounts (mailboxes, Slack, Telegram), the speech
 * recognition, the voice and the test of the microphone and the speech recognition, the notifications and the external AI tools (MCP; a card of its own that loads on its own and takes
 * no part in the scrolling), each in a section with a header that opens and closes it (all open when the page opens; a closed section stays in the page, only hidden, so its
 * data and open dialogs are not lost). A link to the page with the fragment "accounts" (the old accounts page, the dashboard)
 * opens the accounts section and scrolls to its card, and scrolls once more when the AI and the accounts section have their first
 * answer (the cards above grow then and push the accounts card down). The same holds for the fragment "speech" and the speech
 * section, which comes last and loads on its own (it does not take part in that second scroll). Profile, theme and language stay on the profile page.
 * The same holds for the fragments "notifications" (the notifications section, which comes last and loads on its own) and "ai" (the first section; the bell links a used-up budget there).
 * @param open - Which sections are open
 */
import { ChangeDetectionStrategy, Component, DestroyRef, inject, Injector, afterNextRender, signal, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { TranslateModule } from '@ngx-translate/core';
import {
  SETTINGS_ACCOUNTS_FRAGMENT,
  SETTINGS_AI_FRAGMENT,
  SETTINGS_NOTIFICATIONS_FRAGMENT,
  SETTINGS_SPEECH_FRAGMENT,
} from '../../../domain/constants/app-paths.constants';
import { SettingsSectionHeaderComponent } from '../../shared/settings-section-header/settings-section-header.component';
import { AiSettingsComponent } from '../ai-settings/ai-settings.component';
import { AccountsCardComponent } from '../mailboxes/accounts-card.component';
import { McpSettingsCardComponent } from '../mcp/mcp-settings-card.component';
import { OwnerNotificationSettingsCardComponent } from '../owner-notifications/owner-notification-settings-card.component';
import { SpeechMicrophoneTestCardComponent } from '../speech/speech-microphone-test-card.component';
import { SpeechSettingsCardComponent } from '../speech/speech-settings-card.component';
import { SpeechVoiceCardComponent } from '../speech/speech-voice-card.component';
import { SettingsSection } from './settings-section.type';

const LOADING_SECTION_COUNT = 2;

@Component({
  selector: 'app-settings',
  imports: [
    TranslateModule,
    SettingsSectionHeaderComponent,
    AiSettingsComponent,
    AccountsCardComponent,
    SpeechSettingsCardComponent,
    SpeechVoiceCardComponent,
    SpeechMicrophoneTestCardComponent,
    OwnerNotificationSettingsCardComponent,
    McpSettingsCardComponent,
  ],
  templateUrl: './settings.component.html',
  styleUrl: './settings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly accountsFragment = SETTINGS_ACCOUNTS_FRAGMENT;
  protected readonly speechFragment = SETTINGS_SPEECH_FRAGMENT;
  protected readonly aiFragment = SETTINGS_AI_FRAGMENT;
  protected readonly notificationsFragment = SETTINGS_NOTIFICATIONS_FRAGMENT;
  private readonly answered = new Set<SettingsSection>();
  private scrollAgainWhenAnswered = false;
  private scrollTarget = SETTINGS_ACCOUNTS_FRAGMENT;

  protected readonly open = signal<Readonly<Record<SettingsSection, boolean>>>({ ai: true, accounts: true, speech: true, notifications: true, mcp: true });

  ngOnInit(): void {
    this.route.fragment.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((fragment) => {
      if (fragment === SETTINGS_ACCOUNTS_FRAGMENT) this.reveal('accounts', fragment);
      if (fragment === SETTINGS_SPEECH_FRAGMENT) this.reveal('speech', fragment);
      if (fragment === SETTINGS_NOTIFICATIONS_FRAGMENT) this.reveal('notifications', fragment);
      if (fragment === SETTINGS_AI_FRAGMENT) this.reveal('ai', fragment);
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
    if (this.scrollAgainWhenAnswered && this.answered.size === LOADING_SECTION_COUNT) {
      this.scrollAgainWhenAnswered = false;
      this.scrollToTarget();
    }
  }

  private reveal(section: SettingsSection, fragment: string): void {
    this.open.update((state) => ({ ...state, [section]: true }));
    this.scrollTarget = fragment;
    this.scrollAgainWhenAnswered = this.answered.size < LOADING_SECTION_COUNT;
    this.scrollToTarget();
  }

  private scrollToTarget(): void {
    afterNextRender(() => document.getElementById(this.scrollTarget)?.scrollIntoView({ block: 'start' }), { injector: this.injector });
  }
}
