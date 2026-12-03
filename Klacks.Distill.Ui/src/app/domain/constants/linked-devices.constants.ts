// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { LinkedDeviceNetwork } from '../models/linked-devices/linked-device-network.type';

export const LinkedDeviceConstants = {
  POLL_INTERVAL_MS: 2000,
  CANCEL_MAX_SECONDS: 10,
  CANCEL_TIMEOUT_BUFFER_SECONDS: 5,
  START_TIMEOUT_SECONDS: 30,
  PHONE_MIN_DIGITS: 8,
  PHONE_MAX_DIGITS: 15,
} as const;

export const LINK_SECONDS_BY_NETWORK: Readonly<Record<LinkedDeviceNetwork, number>> = {
  WhatsApp: 180,
  Signal: 130,
};

export const WHATSAPP_NETWORK: LinkedDeviceNetwork = 'WhatsApp';
export const SIGNAL_NETWORK: LinkedDeviceNetwork = 'Signal';
export const LINKED_DEVICE_NETWORKS: readonly LinkedDeviceNetwork[] = [WHATSAPP_NETWORK, SIGNAL_NETWORK];

export const LINKED_DEVICE_SIGN_IN_REQUIRED_ERROR = 'SignInRequired';
