// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/**
 * What the Misskey dialog is opened for: a new server (the dialog asks for it first) or the new connection of a stored account (the
 * dialog goes straight to the consent step, with the name shown in its title and the stored server host to check the link against).
 */
export type MisskeyAddRequest =
  | { readonly mode: 'new' }
  | { readonly mode: 'renew'; readonly accountId: string; readonly displayName: string; readonly server: string };
