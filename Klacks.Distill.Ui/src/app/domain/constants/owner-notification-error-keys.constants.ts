// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export const OwnerNotificationErrorKeys = {
  INVALID: 'notifications.error.invalid',
  LANGUAGE: 'notifications.error.language',
  LINK: 'notifications.error.link',
  TOKEN: 'notifications.error.token',
  TOO_LARGE: 'notifications.error.too-large',
  BOT_UNREACHABLE: 'notifications.error.bot-unreachable',
  NO_BOT: 'notifications.error.no-bot',
  NOTHING_RECEIVED: 'notifications.error.nothing-received',
  NOT_READY: 'notifications.error.not-ready',
  COOLDOWN: 'notifications.error.cooldown',
  COOLDOWN_UNKNOWN: 'notifications.error.cooldown-unknown',
  PAIRING_FAILED: 'notifications.error.pairing-failed',
} as const;

export const OwnerNotificationStateKeys = {
  NOT_CONFIGURED: 'notifications.state.not-configured',
  NO_RECIPIENT: 'notifications.state.no-recipient',
  READY: 'notifications.state.ready',
  READY_OFF: 'notifications.state.ready-off',
  TOKEN_REJECTED: 'notifications.state.token-rejected',
  RECIPIENT_UNREACHABLE: 'notifications.state.recipient-unreachable',
} as const;

export const OwnerNotificationBellKeys = {
  LABEL: 'notifications.bell',
  LABEL_COUNT: 'notifications.bell-count',
  EMPTY: 'notifications.bell.empty',
  SETTINGS: 'notifications.bell.settings',
  TELEGRAM_OFF: 'notifications.bell.telegram-off',
  TELEGRAM_ON: 'notifications.bell.telegram-on',
  QUIET: 'notifications.bell.quiet',
  NEXT: 'notifications.bell.next',
} as const;

export const OwnerNotificationPairingKeys = {
  TITLE: 'notifications.pairing.title',
  INTRO: 'notifications.pairing.intro',
  OPEN_LINK: 'notifications.pairing.open-link',
  WAITING: 'notifications.pairing.waiting',
  RECEIVED: 'notifications.pairing.received',
  RECEIVED_HINT: 'notifications.pairing.received-hint',
  EXPIRED: 'notifications.pairing.expired',
  CONNECTED: 'notifications.pairing.connected',
  NONE: 'notifications.pairing.none',
  CONNECT: 'notifications.pairing.connect',
  RECONNECT: 'notifications.pairing.reconnect',
  DISCONNECT: 'notifications.pairing.disconnect',
  CONFIRM: 'notifications.pairing.confirm',
  CANCEL: 'notifications.pairing.cancel',
  CONFIRMED: 'notifications.pairing.confirmed',
} as const;

export const OwnerNotificationTestKeys = {
  DELIVERED: 'notifications.test.delivered',
  AMBIGUOUS: 'notifications.test.ambiguous',
  NOT_SENT: 'notifications.test.not-sent',
  TOKEN_REJECTED: 'notifications.test.token-rejected',
  RECIPIENT_UNREACHABLE: 'notifications.test.recipient-unreachable',
  REFUSED: 'notifications.test.refused',
} as const;
