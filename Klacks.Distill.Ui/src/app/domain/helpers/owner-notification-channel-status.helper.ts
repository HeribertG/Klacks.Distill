// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The i18n key of the line that says where the Telegram channel stands, from the stored settings: no bot yet, a bot without a
 * chat, a token Telegram refused, a chat Telegram cannot reach, ready but switched off, ready.
 * @param settings - The stored notification settings
 */
import { OwnerNotificationChannelState } from '../constants/owner-notifications.constants';
import { OwnerNotificationStateKeys } from '../constants/owner-notification-error-keys.constants';
import { OwnerNotificationSettings } from '../models/owner-notifications/owner-notification-settings.interface';

export function ownerNotificationChannelStatusKey(settings: OwnerNotificationSettings): string {
  if (settings.channelState === OwnerNotificationChannelState.TOKEN_REJECTED) return OwnerNotificationStateKeys.TOKEN_REJECTED;
  if (settings.channelState === OwnerNotificationChannelState.RECIPIENT_UNREACHABLE) return OwnerNotificationStateKeys.RECIPIENT_UNREACHABLE;
  if (!settings.hasBotToken) return OwnerNotificationStateKeys.NOT_CONFIGURED;
  if (!settings.paired) return OwnerNotificationStateKeys.NO_RECIPIENT;
  return settings.telegramEnabled ? OwnerNotificationStateKeys.READY : OwnerNotificationStateKeys.READY_OFF;
}
