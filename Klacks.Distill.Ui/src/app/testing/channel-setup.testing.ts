// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * Builders of the answers of the channel setup guide that the specs flush: one kind of the overview (mail, available, not chosen)
 * and an overview with sensible defaults (an AI is ready, nothing chosen, mail and Telegram listed).
 * @param overrides - The fields that differ from the defaults
 */
import { ChannelSetupEntry } from '../domain/models/channel-setup/channel-setup-entry.interface';
import { ChannelSetupOverview } from '../domain/models/channel-setup/channel-setup-overview.interface';

export const channelSetupEntryOf = (overrides: Partial<ChannelSetupEntry> = {}): ChannelSetupEntry => ({
  kind: 'Imap',
  nameKey: 'account-kind.mail',
  needKey: 'channel-setup.need.mail',
  helpKey: 'channel-setup.help.mail',
  available: true,
  reason: null,
  limitKey: null,
  accounts: 0,
  chosen: false,
  skipped: false,
  done: false,
  installable: false,
  updateAvailable: false,
  ...overrides,
});

export const channelSetupOverviewOf = (overrides: Partial<ChannelSetupOverview> = {}): ChannelSetupOverview => ({
  state: 'NotStarted',
  aiReady: true,
  autoOpened: false,
  channels: [
    channelSetupEntryOf(),
    channelSetupEntryOf({
      kind: 'Telegram',
      nameKey: 'account-kind.telegram',
      needKey: 'channel-setup.need.telegram',
      helpKey: 'channel-setup.help.telegram',
    }),
  ],
  open: [],
  mailRouteServices: [],
  ...overrides,
});
