// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type HelperUnavailableReason =
  | 'NotConfigured'
  | 'PathNotAbsolute'
  | 'FileMissing'
  | 'Writable'
  | 'HashMismatch'
  | 'NoHello'
  | 'WrongNetwork'
  | 'UnsupportedContract';
