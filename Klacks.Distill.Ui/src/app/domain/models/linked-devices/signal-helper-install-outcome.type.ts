// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type SignalHelperInstallOutcome =
  | 'Installed'
  | 'AlreadyInstalled'
  | 'NotPublished'
  | 'DownloadFailed'
  | 'CheckFailed'
  | 'Unsupported'
  | 'CustomPath'
  | 'Busy'
  | 'WriteFailed';
