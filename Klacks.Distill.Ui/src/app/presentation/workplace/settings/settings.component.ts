// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The page "Einstellungen": the AI (providers, models, general), the accounts (mailboxes, Slack, Telegram) with the hidden senders
 * of mail and the approved private destinations (two cards of their own that load on their own and take no part in the scrolling), the speech
 * recognition, the name list of the speech recognition, the voice and the test of the microphone and the speech recognition, the notifications, the external AI tools (MCP; a card of its own that loads on its own and takes
 * no part in the scrolling) and the channel vault (the last section; its card loads on its own as well), each in a section with a header that opens and closes it (all open when the page opens; a closed section stays in the page, only hidden, so its
 * data and open dialogs are not lost). A link to the page with the fragment "accounts" (the old accounts page, the dashboard)
 * opens the accounts section and scrolls to its card, and scrolls once more when the AI and the accounts section have their first
 * answer (the cards above grow then and push the accounts card down). The same holds for the fragment "speech" and the speech
 * section, which comes last and loads on its own (it does not take part in that second scroll). Profile, theme and language stay on the profile page.
 * The same holds for the fragments "notifications" (the notifications section, which comes last and loads on its own) and "ai" (the first section; the bell links a used-up budget there).
 * When the start greeting leads the owner to a first step (FirstStepGuideService), the page also does this for the target of the
 * guide, even when it is already open at that fragment, and after the last scroll it highlights the card of the target control for a
 * few seconds (no pulse with reduced motion) and focuses that control; without the control it focuses the section itself, so the
 * focus never falls back to the page. A plain link with a fragment gets no highlight and no focus.
 * Two icon commands next to the title open or close all sections at once. Below the accounts card sits the closed block "Erweitert"
 * (an own Microsoft application id), which loads on its own and takes no part in the scrolling.
 * @param open - Which sections are open
 */
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, Injector, afterNextRender, signal, untracked, OnInit } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute } from '@angular/router';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule } from '@ngx-translate/core';
import { FirstStepGuideService } from '../../../application/assistant/first-step-guide.service';
import {
  SETTINGS_ACCOUNTS_FRAGMENT,
  SETTINGS_AI_FRAGMENT,
  SETTINGS_NOTIFICATIONS_FRAGMENT,
  SETTINGS_SPEECH_FRAGMENT,
} from '../../../domain/constants/app-paths.constants';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { SettingsSectionHeaderComponent } from '../../shared/settings-section-header/settings-section-header.component';
import { AiSettingsComponent } from '../ai-settings/ai-settings.component';
import { AccountsCardComponent } from '../mailboxes/accounts-card.component';
import { MicrosoftAdvancedComponent } from '../mailboxes/microsoft-advanced/microsoft-advanced.component';
import { McpSettingsCardComponent } from '../mcp/mcp-settings-card.component';
import { OwnerNotificationSettingsCardComponent } from '../owner-notifications/owner-notification-settings-card.component';
import { PrivateDestinationsCardComponent } from '../private-destinations/private-destinations-card.component';
import { SenderBlockCardComponent } from '../sender-block/sender-block-card.component';
import { SpeechGlossaryCardComponent } from '../speech/speech-glossary-card.component';
import { SpeechMicrophoneTestCardComponent } from '../speech/speech-microphone-test-card.component';
import { SpeechSettingsCardComponent } from '../speech/speech-settings-card.component';
import { SpeechVoiceCardComponent } from '../speech/speech-voice-card.component';
import { VaultSettingsCardComponent } from '../vault/vault-settings-card.component';
import {
  SETTINGS_GUIDE_CARD_SELECTOR,
  SETTINGS_GUIDE_FALLBACK_TABINDEX,
  SETTINGS_GUIDE_FOCUS_SELECTORS,
  SETTINGS_GUIDE_HIGHLIGHT_CLASS,
  SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY,
  SETTINGS_GUIDE_HIGHLIGHT_MS,
  SETTINGS_GUIDE_MS_UNIT,
  SETTINGS_GUIDE_TABINDEX_ATTRIBUTE,
} from './settings-guide.constants';
import { SETTINGS_COMMAND_ICONS } from './settings-icons.constants';
import { SettingsSection } from './settings-section.type';

const LOADING_SECTION_COUNT = 2;

@Component({
  selector: 'app-settings',
  imports: [
    TranslateModule,
    FaIconComponent,
    IconCommandDirective,
    SettingsSectionHeaderComponent,
    AiSettingsComponent,
    AccountsCardComponent,
    MicrosoftAdvancedComponent,
    SenderBlockCardComponent,
    PrivateDestinationsCardComponent,
    SpeechSettingsCardComponent,
    SpeechGlossaryCardComponent,
    SpeechVoiceCardComponent,
    SpeechMicrophoneTestCardComponent,
    OwnerNotificationSettingsCardComponent,
    McpSettingsCardComponent,
    VaultSettingsCardComponent,
  ],
  templateUrl: './settings.component.html',
  styleUrl: './settings.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SettingsComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly injector = inject(Injector);
  private readonly destroyRef = inject(DestroyRef);
  private readonly guide = inject(FirstStepGuideService);

  protected readonly accountsFragment = SETTINGS_ACCOUNTS_FRAGMENT;
  protected readonly speechFragment = SETTINGS_SPEECH_FRAGMENT;
  protected readonly aiFragment = SETTINGS_AI_FRAGMENT;
  protected readonly notificationsFragment = SETTINGS_NOTIFICATIONS_FRAGMENT;
  protected readonly icons = SETTINGS_COMMAND_ICONS;
  private readonly answered = new Set<SettingsSection>();
  private scrollAgainWhenAnswered = false;
  private scrollTarget = SETTINGS_ACCOUNTS_FRAGMENT;
  private guideTarget: string | null = null;
  private highlightTimer: ReturnType<typeof setTimeout> | null = null;

  protected readonly open = signal<Readonly<Record<SettingsSection, boolean>>>({ ai: true, accounts: true, speech: true, notifications: true, mcp: true, vault: true });

  constructor() {
    effect(() => {
      const target = this.guide.target();
      if (target === null) return;
      untracked(() => {
        this.guide.clear();
        this.guideTarget = target;
        this.revealFragment(target);
      });
    });
    this.destroyRef.onDestroy(() => {
      if (this.highlightTimer !== null) clearTimeout(this.highlightTimer);
    });
  }

  ngOnInit(): void {
    this.route.fragment.pipe(takeUntilDestroyed(this.destroyRef)).subscribe((fragment) => this.revealFragment(fragment));
  }

  protected isOpen(section: SettingsSection): boolean {
    return this.open()[section];
  }

  protected toggle(section: SettingsSection): void {
    this.open.update((state) => ({ ...state, [section]: !state[section] }));
  }

  protected setAll(open: boolean): void {
    this.open.set({ ai: open, accounts: open, speech: open, notifications: open, mcp: open, vault: open });
  }

  protected onLoaded(section: SettingsSection): void {
    this.answered.add(section);
    if (this.scrollAgainWhenAnswered && this.answered.size === LOADING_SECTION_COUNT) {
      this.scrollAgainWhenAnswered = false;
      this.scrollToTarget();
    }
  }

  private revealFragment(fragment: string | null): void {
    if (fragment === SETTINGS_ACCOUNTS_FRAGMENT) this.reveal('accounts', fragment);
    if (fragment === SETTINGS_SPEECH_FRAGMENT) this.reveal('speech', fragment);
    if (fragment === SETTINGS_NOTIFICATIONS_FRAGMENT) this.reveal('notifications', fragment);
    if (fragment === SETTINGS_AI_FRAGMENT) this.reveal('ai', fragment);
  }

  private reveal(section: SettingsSection, fragment: string): void {
    this.open.update((state) => ({ ...state, [section]: true }));
    this.scrollTarget = fragment;
    this.scrollAgainWhenAnswered = this.answered.size < LOADING_SECTION_COUNT;
    this.scrollToTarget();
  }

  private scrollToTarget(): void {
    afterNextRender(
      () => {
        document.getElementById(this.scrollTarget)?.scrollIntoView({ block: 'start' });
        this.showGuideTarget();
      },
      { injector: this.injector },
    );
  }

  private showGuideTarget(): void {
    const fragment = this.guideTarget;
    if (fragment === null || this.scrollAgainWhenAnswered) return;
    this.guideTarget = null;
    const section = document.getElementById(fragment);
    if (section === null) return;
    const selector = SETTINGS_GUIDE_FOCUS_SELECTORS[fragment];
    const control = selector === undefined ? null : section.querySelector<HTMLElement>(selector);
    if (control === null) {
      if (!section.hasAttribute(SETTINGS_GUIDE_TABINDEX_ATTRIBUTE)) section.setAttribute(SETTINGS_GUIDE_TABINDEX_ATTRIBUTE, SETTINGS_GUIDE_FALLBACK_TABINDEX);
      section.focus({ preventScroll: true });
      return;
    }
    this.highlight(control.closest<HTMLElement>(SETTINGS_GUIDE_CARD_SELECTOR) ?? control);
    control.focus({ preventScroll: true });
  }

  private highlight(card: HTMLElement): void {
    if (this.highlightTimer !== null) clearTimeout(this.highlightTimer);
    card.style.setProperty(SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY, `${SETTINGS_GUIDE_HIGHLIGHT_MS}${SETTINGS_GUIDE_MS_UNIT}`);
    card.classList.add(SETTINGS_GUIDE_HIGHLIGHT_CLASS);
    this.highlightTimer = setTimeout(() => {
      card.classList.remove(SETTINGS_GUIDE_HIGHLIGHT_CLASS);
      card.style.removeProperty(SETTINGS_GUIDE_HIGHLIGHT_DURATION_PROPERTY);
      this.highlightTimer = null;
    }, SETTINGS_GUIDE_HIGHLIGHT_MS);
  }
}
