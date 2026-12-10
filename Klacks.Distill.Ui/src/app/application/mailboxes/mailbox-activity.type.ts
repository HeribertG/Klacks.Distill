// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type MailboxActivity =
  | 'testing'
  | 'saving-password'
  | 'saving-connection'
  | 'deleting'
  | 'renewing-token'
  | 'saving-mode'
  | 'saving-appearance'
  | 'saving-step-back'
  | 'saving-open-links-ask';
