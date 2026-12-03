// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * The fixed words of the owner notifications: the polling intervals, the cap of messages the Api keeps (the same number as its
 * MinHoursBetweenMessages), the kinds of situation with the line text and the page that
 * fixes each, the states of the channel, of a pairing and of a delivery as the API names them, and the codes of its refusals.
 */
import { OwnerNotificationTarget } from '../models/owner-notifications/owner-notification-target.interface';
import { AppPaths, SETTINGS_ACCOUNTS_FRAGMENT, SETTINGS_AI_FRAGMENT } from './app-paths.constants';

export const OWNER_NOTIFICATIONS_POLL_INTERVAL_MS = 60000;
export const OWNER_NOTIFICATION_PAIRING_POLL_MS = 3000;
export const OWNER_NOTIFICATION_PAIRING_MAX_CONSECUTIVE_FAILURES = 3;
export const OWNER_NOTIFICATION_MIN_HOURS_BETWEEN_MESSAGES = 2;
export const DEFAULT_NOTIFICATION_LANGUAGE = 'de';

export const OwnerNotificationKind = {
  DEADLINE_SOON: 'DeadlineSoon',
  SIGN_IN_LOST: 'SignInLost',
  BUDGET_USED_UP: 'BudgetUsedUp',
  FETCH_FAILING: 'FetchFailing',
} as const;

export const OwnerNotificationChannelState = {
  NOT_CONFIGURED: 'NotConfigured',
  READY: 'Ready',
  TOKEN_REJECTED: 'TokenRejected',
  RECIPIENT_UNREACHABLE: 'RecipientUnreachable',
} as const;

export const BotPairingState = {
  NONE: 'None',
  WAITING: 'Waiting',
  RECEIVED: 'Received',
  EXPIRED: 'Expired',
} as const;

export const OwnerNotificationOutcome = {
  DELIVERED: 'Delivered',
  AMBIGUOUS: 'Ambiguous',
  NOT_SENT: 'NotSent',
  TOKEN_REJECTED: 'TokenRejected',
  RECIPIENT_UNREACHABLE: 'RecipientUnreachable',
  REFUSED: 'Refused',
} as const;

export const OwnerNotificationErrorCode = {
  NO_BOT: 'NoBot',
  PAIRING_BUSY: 'PairingBusy',
  NOTHING_RECEIVED: 'NothingReceived',
} as const;

export const OWNER_NOTIFICATION_KIND_ORDER = [
  OwnerNotificationKind.DEADLINE_SOON,
  OwnerNotificationKind.SIGN_IN_LOST,
  OwnerNotificationKind.FETCH_FAILING,
  OwnerNotificationKind.BUDGET_USED_UP,
] as const;

export const OWNER_NOTIFICATION_KIND_KEYS: Readonly<Record<(typeof OWNER_NOTIFICATION_KIND_ORDER)[number], string>> = {
  [OwnerNotificationKind.DEADLINE_SOON]: 'notifications.kind.deadline-soon',
  [OwnerNotificationKind.SIGN_IN_LOST]: 'notifications.kind.sign-in-lost',
  [OwnerNotificationKind.FETCH_FAILING]: 'notifications.kind.fetch-failing',
  [OwnerNotificationKind.BUDGET_USED_UP]: 'notifications.kind.budget-used-up',
};

export const OWNER_NOTIFICATION_KIND_TARGETS: Readonly<Record<(typeof OWNER_NOTIFICATION_KIND_ORDER)[number], OwnerNotificationTarget>> = {
  [OwnerNotificationKind.DEADLINE_SOON]: { path: `/${AppPaths.NOTES}`, fragment: null },
  [OwnerNotificationKind.SIGN_IN_LOST]: { path: `/${AppPaths.SETTINGS}`, fragment: SETTINGS_ACCOUNTS_FRAGMENT },
  [OwnerNotificationKind.FETCH_FAILING]: { path: `/${AppPaths.SETTINGS}`, fragment: SETTINGS_ACCOUNTS_FRAGMENT },
  [OwnerNotificationKind.BUDGET_USED_UP]: { path: `/${AppPaths.SETTINGS}`, fragment: SETTINGS_AI_FRAGMENT },
};
