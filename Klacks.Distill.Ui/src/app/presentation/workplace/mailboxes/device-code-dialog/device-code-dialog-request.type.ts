// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type DeviceCodeDialogRequest =
  | { readonly mode: 'new'; readonly displayName: string; readonly mailboxAddress: string }
  | { readonly mode: 'renew'; readonly accountId: string; readonly displayName: string }
  | { readonly mode: 'open-links'; readonly accountId: string; readonly displayName: string };
