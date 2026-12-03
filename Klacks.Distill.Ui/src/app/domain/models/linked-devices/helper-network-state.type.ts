// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type HelperNetworkState =
  | 'NotLinked'
  | 'Linking'
  | 'Idle'
  | 'Connecting'
  | 'Connected'
  | 'Outdated'
  | 'LoggedOut'
  | 'TempBanned'
  | 'KeysInUse'
  | 'PrimaryIdle'
  | 'Unreachable';
