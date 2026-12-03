// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';
import { HelperNetworkState } from '../../domain/models/linked-devices/helper-network-state.type';
import { HelperUnavailableReason } from '../../domain/models/linked-devices/helper-unavailable-reason.type';
import { LinkFailureReason } from '../../domain/models/linked-devices/link-failure-reason.type';
import { MAILBOX_GONE_KEY } from '../mailboxes/mailbox-text-keys.constants';

export const LINK_EXPIRED_KEY = 'linked-device.failure.expired';
export const LINK_UNKNOWN_FAILURE_KEY = 'linked-device.failure.unknown';
export const LINK_GONE_KEY = 'linked-device.failure.gone';
export const LINK_CONNECTION_LOST_KEY = 'linked-device.status.connection-lost';
export const LINK_SERVER_ERROR_KEY = 'linked-device.status.server-error';
export const LINK_START_INVALID_KEY = 'linked-device.error.start-invalid';
const LINK_CANCELLED_KEY = 'linked-device.failure.cancelled';
const LINK_NETWORK_REFUSED_KEY = 'linked-device.failure.network-refused';
const LINK_HELPER_FAILED_KEY = 'linked-device.failure.helper-failed';

export const LINK_FAILURE_KEYS: Readonly<Record<LinkFailureReason, string>> = {
  Expired: LINK_EXPIRED_KEY,
  Cancelled: LINK_CANCELLED_KEY,
  BusinessAccount: 'linked-device.failure.business-account',
  AlreadyLinked: 'linked-device.failure.already-linked',
  NetworkRefused: LINK_NETWORK_REFUSED_KEY,
  Outdated: 'linked-device.failure.outdated',
  HelperFailed: LINK_HELPER_FAILED_KEY,
  WrongAccount: 'linked-device.failure.wrong-account',
};

export const LINK_RESTARTABLE_KEYS: readonly string[] = [
  LINK_EXPIRED_KEY,
  LINK_CANCELLED_KEY,
  LINK_NETWORK_REFUSED_KEY,
  LINK_HELPER_FAILED_KEY,
  LINK_GONE_KEY,
  LINK_UNKNOWN_FAILURE_KEY,
];

export const LINK_REFUSAL_KIND_KEYS: Readonly<Record<string, string>> = {
  HelperMissing: 'linked-device.error.helper-missing',
  HelperRejected: 'linked-device.error.helper-rejected',
  LinkPending: 'linked-device.error.link-pending',
  NotLinkedDeviceAccount: 'linked-device.error.not-linked-device',
  StillLinked: 'linked-device.error.still-linked',
};

export const LINK_START_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.BAD_REQUEST]: 'linked-device.error.invalid',
  [HttpStatus.PAYLOAD_TOO_LARGE]: 'linked-device.error.invalid',
  [HttpStatus.CONFLICT]: 'linked-device.error.helper-missing',
  [HttpStatus.TOO_MANY_REQUESTS]: 'linked-device.error.link-pending',
};

export const RELINK_START_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  ...LINK_START_ERROR_KEYS,
  [HttpStatus.NOT_FOUND]: MAILBOX_GONE_KEY,
};

export const HELPER_REASON_KEYS: Readonly<Record<HelperUnavailableReason, string>> = {
  NotConfigured: 'linked-device.helper.reason.not-installed',
  PathNotAbsolute: 'linked-device.helper.reason.not-installed',
  FileMissing: 'linked-device.helper.reason.not-installed',
  Writable: 'linked-device.helper.reason.writable',
  HashMismatch: 'linked-device.helper.reason.hash-mismatch',
  NoHello: 'linked-device.helper.reason.no-hello',
  WrongNetwork: 'linked-device.helper.reason.wrong-network',
  UnsupportedContract: 'linked-device.helper.reason.unsupported-contract',
};

export const HELPER_UNKNOWN_REASON_KEY = 'linked-device.helper.reason.unknown';
export const HELPER_CHECKING_KEY = 'linked-device.helper.checking';
export const HELPER_CHECK_FAILED_KEY = 'linked-device.helper.check-failed';

export const SESSION_STATE_KEYS: Readonly<Record<HelperNetworkState, string>> = {
  NotLinked: 'linked-device.session.state.not-linked',
  Linking: 'linked-device.session.state.linking',
  Idle: 'linked-device.session.state.idle',
  Connecting: 'linked-device.session.state.connecting',
  Connected: 'linked-device.session.state.connected',
  Outdated: 'linked-device.session.state.outdated',
  LoggedOut: 'linked-device.session.state.logged-out',
  TempBanned: 'linked-device.session.state.temp-banned',
  KeysInUse: 'linked-device.session.state.keys-in-use',
  PrimaryIdle: 'linked-device.session.state.primary-idle',
  Unreachable: 'linked-device.session.state.unreachable',
};

export const RESTART_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.NOT_FOUND]: 'linked-device.session.restart-unknown',
  [HttpStatus.CONFLICT]: 'linked-device.session.restart-not-stopped',
};
