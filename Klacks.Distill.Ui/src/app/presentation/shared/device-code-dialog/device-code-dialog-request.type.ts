// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the Microsoft sign-in dialog is opened for. In the open-links mode, ask: true first shows the setup prompt (set up now,
 * later, do not ask again) instead of starting the sign-in at once, and openMailAfter: true names the closing button of a finished
 * setup after the mail it will open.
 */
export type DeviceCodeDialogRequest =
  | { readonly mode: 'new'; readonly displayName: string; readonly mailboxAddress: string }
  | { readonly mode: 'renew'; readonly accountId: string; readonly displayName: string }
  | {
      readonly mode: 'open-links';
      readonly accountId: string;
      readonly displayName: string;
      readonly ask?: boolean;
      readonly openMailAfter?: boolean;
    };
