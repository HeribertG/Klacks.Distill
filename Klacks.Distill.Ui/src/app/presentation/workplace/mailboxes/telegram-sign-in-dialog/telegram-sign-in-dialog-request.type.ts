// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

export type TelegramSignInDialogRequest =
  | { readonly mode: 'new' }
  | { readonly mode: 'renew'; readonly accountId: string; readonly displayName: string };
