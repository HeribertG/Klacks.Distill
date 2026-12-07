// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The bubble of the channel setup guide at the assistant bar. Selection: every kind the server sent, in its order, as a checkbox with
 * the line "what you need"; a kind with an account is marked connected and stays selectable; a kind not available here is disabled and
 * says why; a limitation is shown under its kind; the services that come by mail are named under the list; "Los" sends the picked
 * kinds, "Später" postpones. Channel: the progress, the help text of the current kind and the word buttons "Dialog öffnen",
 * "Überspringen" and "Später". Finished: what is connected and what was skipped, and a close button. A failed call the owner started
 * is shown also while the guide is closed, with a close button. All texts are fixed translations; a key from the server is used only
 * through channelTextKey; an unknown reason shows the fallback text. The bubble sits in a status region that is always there, so a screen reader announces a change.
 */
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { TranslateModule, TranslateService } from '@ngx-translate/core';
import { ChannelSetupGuideService } from '../../../application/channel-setup/channel-setup-guide.service';
import { CHANNEL_NAME_SEPARATOR, CHANNEL_SETUP_TEXT_FALLBACK_KEY, CHANNEL_UNAVAILABLE_KEYS } from '../../../domain/constants/channel-setup.constants';
import { channelTextKey } from '../../../domain/helpers/channel-text-key.helper';
import { ChannelSetupEntry } from '../../../domain/models/channel-setup/channel-setup-entry.interface';
import { ChannelUnavailableReason } from '../../../domain/models/channel-setup/channel-unavailable-reason.type';
import { SourceKind } from '../../../domain/models/mailboxes/source-kind.type';

const CHANNEL_SETUP_NONE_KEY = 'channel-setup.none';

@Component({
  selector: 'app-channel-setup-bubble',
  imports: [TranslateModule],
  templateUrl: './channel-setup-bubble.component.html',
  styleUrl: './channel-setup-bubble.component.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class ChannelSetupBubbleComponent {
  protected readonly guide = inject(ChannelSetupGuideService);
  protected readonly textKey = channelTextKey;
  private readonly translate = inject(TranslateService);
  private readonly picked = signal<ReadonlySet<SourceKind>>(new Set());

  protected readonly channels = computed<readonly ChannelSetupEntry[]>(() => this.guide.overview()?.channels ?? []);
  protected readonly mailServices = computed(() => (this.guide.overview()?.mailRouteServices ?? []).join(CHANNEL_NAME_SEPARATOR));
  protected readonly currentEntry = computed(() => this.channels().find((channel) => channel.kind === this.guide.current()) ?? null);
  protected readonly connectedKeys = computed(() => this.channels().filter((channel) => channel.chosen && channel.done).map((channel) => channel.nameKey));
  protected readonly skippedKeys = computed(() => this.channels().filter((channel) => channel.chosen && channel.skipped).map((channel) => channel.nameKey));
  protected readonly canGo = computed(() => this.picked().size > 0 && !this.guide.busy());

  protected reasonKey(reason: ChannelUnavailableReason): string {
    return Object.hasOwn(CHANNEL_UNAVAILABLE_KEYS, reason) ? CHANNEL_UNAVAILABLE_KEYS[reason] : CHANNEL_SETUP_TEXT_FALLBACK_KEY;
  }

  protected isPicked(kind: SourceKind): boolean {
    return this.picked().has(kind);
  }

  protected toggle(entry: ChannelSetupEntry): void {
    if (!entry.available) return;
    const next = new Set(this.picked());
    if (next.has(entry.kind)) next.delete(entry.kind);
    else next.add(entry.kind);
    this.picked.set(next);
  }

  protected go(): void {
    this.guide.choose(this.channels().filter((channel) => this.picked().has(channel.kind)).map((channel) => channel.kind));
    this.picked.set(new Set());
  }

  protected currentName(): string {
    const entry = this.currentEntry();
    return entry === null ? '' : this.translate.instant(channelTextKey(entry.nameKey));
  }

  protected namesOf(keys: readonly string[]): string {
    return keys.length === 0
      ? this.translate.instant(CHANNEL_SETUP_NONE_KEY)
      : keys.map((key) => this.translate.instant(channelTextKey(key))).join(CHANNEL_NAME_SEPARATOR);
  }
}
