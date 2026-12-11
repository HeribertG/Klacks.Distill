// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bubble of the channel setup guide at the assistant bar. Selection: every kind the server sent, in its order, as a checkbox with
 * the line "what you need"; a kind with an account is marked connected and stays selectable; a kind not available here is disabled and
 * says why; a kind whose helper the server can install itself (Signal) offers «Hilfsprogramm einspielen» (or «Neue Version einspielen»)
 * with progress and result (the result stays under Signal after a success and is forgotten when the guide closes) and reads the guide
 * again after a success, so the kind becomes selectable; a limitation is shown under its kind; the services that come by mail are named under the list; "Los" sends the picked
 * kinds (the ticks live in the guide service, so folding the bar keeps them; a running reload never blocks a tick; the name and the
 * line "what you need" are both labels of the checkbox, so a click on either ticks it), "Später" postpones. In the selection and the channel view a close icon (X) at the top counts like "Später": it postpones, so
 * a guide that opened by itself comes back once at the next start. The intro of the selection and the help text of a kind carry the
 * explain icon (the guide in general, the kind's own topic). Channel: the progress, the help text of the current kind, the setup playbook of that kind (its own panel) and the word buttons "Dialog öffnen",
 * "Überspringen" and "Später". Later: one line naming the chosen kinds that are not connected ("Später kannst du noch … anbinden"),
 * without a button; the owner's next click or deliberate key anywhere closes it (Escape, Enter or a character; not Tab, Shift,
 * the other modifiers or the arrows, so moving the focus or a screen reader does not lose it). A failed call the owner started
 * is shown also while the guide is closed, with a close button. All texts are fixed translations; a key from the server is used only
 * through channelTextKey; an unknown reason shows the fallback text. The bubble sits in a status region that is always there, so a screen reader announces a change.
 */
import { ChangeDetectionStrategy, Component, computed, effect, inject, untracked } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { FaIconComponent } from '@fortawesome/angular-fontawesome';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { SignalHelperInstallService } from '../../../application/linked-devices/signal-helper-install.service';
import {
  SIGNAL_HELPER_INSTALL_KEY,
  SIGNAL_HELPER_INSTALLING_KEY,
  SIGNAL_HELPER_UPDATE_AVAILABLE_KEY,
  SIGNAL_HELPER_UPDATE_KEY,
} from '../../../application/linked-devices/signal-helper-install-text-keys.constants';
import {
  CHANNEL_GUIDE_CLOSED_VIEW,
  CHANNEL_GUIDE_LATER_VIEW,
  CHANNEL_NAME_SEPARATOR,
  CHANNEL_SETUP_CLOSE_KEY,
  CHANNEL_SETUP_TEXT_FALLBACK_KEY,
  CHANNEL_UNAVAILABLE_KEYS,
} from '../../../domain/constants/channel-setup.constants';
import { CHANNEL_EXPLAIN_TOPICS } from '../../../domain/constants/explain-topics.constants';
import { SIGNAL_KIND } from '../../../domain/constants/source-kinds.constants';
import { channelTextKey } from '../../../domain/helpers/channel-text-key.helper';
import { isDeliberateKey } from '../../../domain/helpers/deliberate-key.helper';
import { nameList } from '../../../domain/helpers/name-list.helper';
import { ChannelGuideView } from '../../../domain/models/channel-setup/channel-guide-view.type';
import { ChannelSetupEntry } from '../../../domain/models/channel-setup/channel-setup-entry.interface';
import { ChannelUnavailableReason } from '../../../domain/models/channel-setup/channel-unavailable-reason.type';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';
import { ExplainButtonComponent } from '../../shared/explain-button/explain-button.component';
import { IconCommandDirective } from '../../shared/icon-command/icon-command.directive';
import { CHANNEL_SETUP_ICONS } from './channel-setup-icons.constants';
import { SetupPlaybookPanelComponent } from './setup-playbook-panel/setup-playbook-panel.component';

const CLOSABLE_VIEWS: readonly ChannelGuideView[] = ['selection', 'channel'];

@Component({
  selector: 'app-channel-setup-bubble',
  imports: [TranslateModule, FaIconComponent, IconCommandDirective, SetupPlaybookPanelComponent, ExplainButtonComponent],
  templateUrl: './channel-setup-bubble.component.html',
  styleUrl: './channel-setup-bubble.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
  host: {
    '(document:pointerdown)': 'dismissLater()',
    '(document:keydown)': 'dismissLaterOnKey($event)',
  },
})
export class ChannelSetupBubbleComponent {
  protected readonly guide = inject(ChannelSetupGuideService);
  protected readonly signalInstall = inject(SignalHelperInstallService);
  protected readonly textKey = channelTextKey;
  protected readonly channelTopics = CHANNEL_EXPLAIN_TOPICS;
  protected readonly icons = CHANNEL_SETUP_ICONS;
  protected readonly closeLaterKey = CHANNEL_SETUP_CLOSE_KEY;
  protected readonly installKey = SIGNAL_HELPER_INSTALL_KEY;
  protected readonly updateKey = SIGNAL_HELPER_UPDATE_KEY;
  protected readonly installingKey = SIGNAL_HELPER_INSTALLING_KEY;
  protected readonly updateAvailableKey = SIGNAL_HELPER_UPDATE_AVAILABLE_KEY;
  private readonly translate = inject(TranslateService);
  private readonly languageChange = toSignal(this.translate.onLangChange, { initialValue: null });

  protected readonly channels = computed<readonly ChannelSetupEntry[]>(() => this.guide.overview()?.channels ?? []);
  protected readonly mailServices = computed(() => (this.guide.overview()?.mailRouteServices ?? []).join(CHANNEL_NAME_SEPARATOR));
  protected readonly currentEntry = computed(() => this.channels().find((channel) => channel.kind === this.guide.current()) ?? null);
  protected readonly laterNames = computed(() => {
    this.languageChange();
    const names = this.guide.unconnected().map((channel) => this.translate.instant(channelTextKey(channel.nameKey)));
    return nameList(names, this.translate.currentLang);
  });
  protected readonly canGo = computed(() => this.guide.picked().size > 0 && !this.guide.busy());
  protected readonly closable = computed(() => CLOSABLE_VIEWS.includes(this.guide.view()));

  constructor() {
    effect(() => {
      if (this.guide.view() === CHANNEL_GUIDE_CLOSED_VIEW) untracked(() => this.signalInstall.reset());
    });
    const seen = this.signalInstall.installs();
    effect(() => {
      if (this.signalInstall.installs() !== seen) untracked(() => this.guide.loadOverview());
    });
  }

  protected showsInstall(entry: ChannelSetupEntry): boolean {
    return entry.installable || entry.updateAvailable || (entry.kind === SIGNAL_KIND && this.signalInstall.resultKey() !== null);
  }

  protected reasonKey(reason: ChannelUnavailableReason): string {
    return Object.hasOwn(CHANNEL_UNAVAILABLE_KEYS, reason) ? CHANNEL_UNAVAILABLE_KEYS[reason] : CHANNEL_SETUP_TEXT_FALLBACK_KEY;
  }

  protected isPicked(kind: SourceKind): boolean {
    return this.guide.picked().has(kind);
  }

  protected toggle(entry: ChannelSetupEntry): void {
    if (entry.available) this.guide.togglePick(entry.kind);
  }

  protected installHelper(): void {
    this.signalInstall.install();
  }

  protected go(): void {
    const picked = this.guide.picked();
    this.guide.choose(this.channels().filter((channel) => channel.available && picked.has(channel.kind)).map((channel) => channel.kind));
  }

  protected currentName(): string {
    const entry = this.currentEntry();
    return entry === null ? '' : this.translate.instant(channelTextKey(entry.nameKey));
  }

  protected dismissLater(): void {
    if (this.guide.view() === CHANNEL_GUIDE_LATER_VIEW) this.guide.close();
  }

  protected dismissLaterOnKey(event: KeyboardEvent): void {
    if (isDeliberateKey(event)) this.dismissLater();
  }
}
