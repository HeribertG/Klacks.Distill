// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

import { HttpStatus } from '../../domain/constants/http-status.constants';
import { HelperUnavailableReason } from '../../domain/models/linked-devices/helper-unavailable-reason.type';
import { SignalHelperInstallOutcome } from '../../domain/models/linked-devices/signal-helper-install-outcome.type';

export const SIGNAL_HELPER_INSTALL_KEY = 'linked-device.signal-helper.install';
export const SIGNAL_HELPER_UPDATE_KEY = 'linked-device.signal-helper.update';
export const SIGNAL_HELPER_INSTALLING_KEY = 'linked-device.signal-helper.installing';
export const SIGNAL_HELPER_UPDATE_AVAILABLE_KEY = 'linked-device.signal-helper.update-available';
export const SIGNAL_HELPER_UNKNOWN_OUTCOME_KEY = 'linked-device.signal-helper.outcome.unknown';
const SIGNAL_HELPER_BUSY_KEY = 'linked-device.signal-helper.outcome.busy';

export const SIGNAL_HELPER_SUCCESS_OUTCOMES: readonly SignalHelperInstallOutcome[] = ['Installed', 'AlreadyInstalled'];

export const SIGNAL_HELPER_OUTCOME_KEYS: Readonly<Record<SignalHelperInstallOutcome, string>> = {
  Installed: 'linked-device.signal-helper.outcome.installed',
  AlreadyInstalled: 'linked-device.signal-helper.outcome.already-installed',
  NotPublished: 'linked-device.signal-helper.outcome.not-published',
  DownloadFailed: 'linked-device.signal-helper.outcome.download-failed',
  CheckFailed: 'linked-device.signal-helper.outcome.check-failed',
  Unsupported: 'linked-device.signal-helper.outcome.unsupported',
  CustomPath: 'linked-device.signal-helper.outcome.custom-path',
  Busy: SIGNAL_HELPER_BUSY_KEY,
  WriteFailed: 'linked-device.signal-helper.outcome.write-failed',
};

const SIGNAL_HELPER_NOT_INSTALLED_KEY = 'linked-device.signal-helper.reason.not-installed';
const SIGNAL_HELPER_REINSTALL_KEY = 'linked-device.signal-helper.reason.reinstall';
const SIGNAL_HELPER_STATE_MISSING_KEY = 'linked-device.signal-helper.state.missing';
const SIGNAL_HELPER_STATE_REJECTED_KEY = 'linked-device.signal-helper.state.rejected';
const SIGNAL_HELPER_STATE_OUTDATED_KEY = 'linked-device.signal-helper.state.outdated';

export const SIGNAL_HELPER_MANAGED_REASON_KEYS: Readonly<Partial<Record<HelperUnavailableReason, string>>> = {
  NotConfigured: SIGNAL_HELPER_NOT_INSTALLED_KEY,
  PathNotAbsolute: SIGNAL_HELPER_NOT_INSTALLED_KEY,
  FileMissing: SIGNAL_HELPER_NOT_INSTALLED_KEY,
  HashMismatch: SIGNAL_HELPER_REINSTALL_KEY,
};

export const SIGNAL_HELPER_MANAGED_STATE_KEYS: Readonly<Record<string, string>> = {
  'last-error.linked-device-helper-missing': SIGNAL_HELPER_STATE_MISSING_KEY,
  'connection-test.kind.linked-device-helper-missing': SIGNAL_HELPER_STATE_MISSING_KEY,
  'last-error.linked-device-helper-rejected': SIGNAL_HELPER_STATE_REJECTED_KEY,
  'connection-test.kind.linked-device-helper-rejected': SIGNAL_HELPER_STATE_REJECTED_KEY,
  'last-error.linked-device-helper-outdated': SIGNAL_HELPER_STATE_OUTDATED_KEY,
  'connection-test.kind.linked-device-helper-outdated': SIGNAL_HELPER_STATE_OUTDATED_KEY,
};

export const SIGNAL_HELPER_INSTALL_ERROR_KEYS: Readonly<Partial<Record<number, string>>> = {
  [HttpStatus.CONFLICT]: SIGNAL_HELPER_BUSY_KEY,
};
